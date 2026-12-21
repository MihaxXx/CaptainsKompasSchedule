using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CaptainsKompasSchedule.Services;

/// <summary>
/// Calls the site's Next.js server actions. The site has no REST endpoint for the schedule: the browser posts
/// to a page with a <c>next-action</c> id and receives the result in the React flight format. The action ids
/// change with every site deployment, so none is built in: each is discovered from the site's public scripts
/// on first use, cached, and discovered again when the server rejects it.
/// </summary>
public sealed partial class KompasApi(HttpClient http, SupabaseAuth auth)
{
    private const string HydrationAction = "fetchHydrationBundle";

    private const string MeAction = "getMe";

    private const string ActionPreferencePrefix = "kompas.action.";

    private const string CookieName = "sb-captains-kompas-auth-token";

    private const string ActionPath = "/";

    private static readonly string[] _knownActions = [HydrationAction, MeAction];

    /// <summary>
    /// Fetches whole collections such as "scheduleTemplates" or "scheduleEvents" in one request, the way the
    /// site hydrates its client store. Rows stored as a <c>spec</c> JSON column are unwrapped so each element
    /// is the row's own object.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<JsonElement>>> FetchCollectionsAsync(
        params string[] collections)
    {
        object argument = new
        {
            candidates = false,
            collections,
            dicts = Array.Empty<string>(),
            lists = Array.Empty<string>()
        };
        return UnwrapBundle(await CallActionAsync(HydrationAction, [argument]), collections);
    }

    /// <summary>
    /// Fetches the signed-in user's own account record, which names the roster entry they correspond to.
    /// </summary>
    public Task<JsonElement> FetchMeAsync() => CallActionAsync(MeAction, []);

    private static string CookieValue(string sessionJson) =>
        "base64-" + Convert.ToBase64String(Encoding.UTF8.GetBytes(sessionJson))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static IReadOnlyDictionary<string, IReadOnlyList<JsonElement>> UnwrapBundle(
        JsonElement result, string[] collections)
    {
        if (result.ValueKind != JsonValueKind.Object)
        {
            throw new KompasApiException("Неожиданный ответ сервера");
        }

        Dictionary<string, IReadOnlyList<JsonElement>> bundle = [];
        foreach (string collection in collections)
        {
            bundle[collection] = result.TryGetProperty(collection, out JsonElement rows)
                ? UnwrapRows(rows)
                : throw new KompasApiException("Неожиданный ответ сервера");
        }

        return bundle;
    }

    private static IReadOnlyList<JsonElement> UnwrapRows(JsonElement result)
    {
        if (result.ValueKind != JsonValueKind.Array)
        {
            throw new KompasApiException("Неожиданный ответ сервера");
        }

        List<JsonElement> rows = [];
        foreach (JsonElement row in result.EnumerateArray())
        {
            if (row.ValueKind == JsonValueKind.Object && row.TryGetProperty("spec", out JsonElement spec)
                && spec.ValueKind == JsonValueKind.Object)
            {
                rows.Add(WithId(spec, row));
            }
            else
            {
                rows.Add(row.Clone());
            }
        }

        return rows;
    }

    private static JsonElement WithId(JsonElement spec, JsonElement row)
    {
        if (spec.TryGetProperty("id", out _) || !row.TryGetProperty("id", out JsonElement id))
        {
            return spec.Clone();
        }

        Dictionary<string, JsonElement> merged = spec.EnumerateObject().ToDictionary(p => p.Name, p => p.Value);
        merged["id"] = id;
        return JsonSerializer.SerializeToElement(merged);
    }

    /// <summary>
    /// Extracts the return value from a flight response: line "0" points at the result line with "$@id".
    /// </summary>
    private static JsonElement ParseFlight(string body)
    {
        Dictionary<string, string> lines = [];
        foreach (string line in body.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            int colon = line.IndexOf(':');
            if (colon > 0)
            {
                lines[line[..colon]] = line[(colon + 1)..];
            }
        }

        try
        {
            using JsonDocument root = JsonDocument.Parse(lines["0"]);
            string reference = root.RootElement.GetProperty("a").GetString() ?? "";
            if (!reference.StartsWith("$@"))
            {
                throw new KompasApiException("Неожиданный ответ сервера");
            }

            using JsonDocument result = JsonDocument.Parse(lines[reference[2..]]);
            return result.RootElement.Clone();
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException)
        {
            throw new KompasApiException("Неожиданный ответ сервера");
        }
    }

    private async Task<JsonElement> CallActionAsync(string actionName, object[] arguments)
    {
        string session = await auth.GetSessionJsonAsync();
        string preferenceKey = ActionPreferencePrefix + actionName;
        string actionId = Preferences.Default.Get(preferenceKey, "");
        if (actionId.Length == 0)
        {
            actionId = await DiscoverActionIdAsync(session, actionName);
        }

        try
        {
            return await PostAsync(actionId, session, arguments);
        }
        catch (ActionNotFoundException)
        {
            actionId = await DiscoverActionIdAsync(session, actionName);
            return await PostAsync(actionId, session, arguments);
        }
    }

    private async Task<JsonElement> PostAsync(string actionId, string session, object[] arguments)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, ActionPath)
        {
            Content = new StringContent(JsonSerializer.Serialize(arguments), Encoding.UTF8, "text/plain")
        };
        request.Headers.Add("next-action", actionId);
        request.Headers.Add("Accept", "text/x-component");
        request.Headers.Add("Origin", http.BaseAddress!.GetLeftPart(UriPartial.Authority));
        request.Headers.Add("Cookie", $"{CookieName}={CookieValue(session)}");

        using HttpResponseMessage response = await http.SendAsync(request);
        string body = await response.Content.ReadAsStringAsync();
        if ((int)response.StatusCode == 404 || body.Contains("Server action not found"))
        {
            throw new ActionNotFoundException();
        }

        ThrowIfRedirected(response);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentType?.MediaType != "text/x-component")
        {
            throw new AuthRequiredException("Сессия отклонена сервером, войдите снова");
        }

        return ParseFlight(body);
    }

    /// <summary>
    /// Scans the scripts the page loads, then the lazily loaded chunks, for the ids of all known actions, caches
    /// every id found, and returns the one asked for.
    /// </summary>
    private async Task<string> DiscoverActionIdAsync(string session, string actionName)
    {
        string page = await GetStringAsync(ActionPath, session);
        Match runtime = RuntimeChunkRegex().Match(page);
        if (!runtime.Success)
        {
            throw new KompasApiException("Не удалось определить версию сайта");
        }

        List<string> scripts = [.. ScriptRegex().Matches(page).Select(m => m.Value).Distinct()];
        string runtimeScript = await GetStringAsync(runtime.Value, null);
        scripts.AddRange(LazyChunkRegex().Matches(runtimeScript)
            .Select(m => $"/_next/static/chunks/{m.Groups[1].Value}.{m.Groups[2].Value}.js")
            .Except(scripts));

        Dictionary<string, string> found = [];
        foreach (string script in scripts)
        {
            string? content = await TryGetStringAsync(script, null);
            foreach (Match action in ActionRegex().Matches(content ?? ""))
            {
                if (_knownActions.Contains(action.Groups[2].Value))
                {
                    found[action.Groups[2].Value] = action.Groups[1].Value;
                }
            }

            if (_knownActions.All(found.ContainsKey))
            {
                break;
            }
        }

        foreach ((string name, string id) in found)
        {
            Preferences.Default.Set(ActionPreferencePrefix + name, id);
        }

        return found.TryGetValue(actionName, out string? actionId)
            ? actionId
            : throw new KompasApiException("Не удалось определить версию сайта");
    }

    private async Task<string> GetStringAsync(string path, string? session) =>
        await TryGetStringAsync(path, session)
        ?? throw new KompasApiException("Не удалось определить версию сайта");

    /// <summary>
    /// Returns the body, or null when the server does not serve <paramref name="path"/>. Candidate script
    /// paths guessed from the page may not exist, which must not abort the scan. The session is sent only when
    /// one is given; public scripts are fetched without it.
    /// </summary>
    private async Task<string?> TryGetStringAsync(string path, string? session)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, path);
        if (session is not null)
        {
            request.Headers.Add("Cookie", $"{CookieName}={CookieValue(session)}");
        }

        using HttpResponseMessage response = await http.SendAsync(request);
        if (session is not null)
        {
            ThrowIfRedirected(response);
        }

        return response.IsSuccessStatusCode ? await response.Content.ReadAsStringAsync() : null;
    }

    /// <summary>
    /// Redirects are never followed, so the session cannot leave the site. A redirect to the login page means
    /// the server rejected the session.
    /// </summary>
    private static void ThrowIfRedirected(HttpResponseMessage response)
    {
        if ((int)response.StatusCode is >= 300 and < 400)
        {
            throw new AuthRequiredException("Сессия отклонена сервером, войдите снова");
        }
    }

    [GeneratedRegex(@"/_next/static/chunks/webpack-[0-9a-f]+\.js")]
    private static partial Regex RuntimeChunkRegex();

    [GeneratedRegex(@"/_next/static/chunks/[A-Za-z0-9/_.-]+\.js")]
    private static partial Regex ScriptRegex();

    [GeneratedRegex(@"(\d+):""([0-9a-f]{16})""")]
    private static partial Regex LazyChunkRegex();

    [GeneratedRegex(@"createServerReference\)\(""([0-9a-f]{40,})""[^)]*""(\w+)""\)")]
    private static partial Regex ActionRegex();
}
