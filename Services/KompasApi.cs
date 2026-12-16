using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CaptainsKompasSchedule.Services;

/// <summary>
/// Calls the site's Next.js server actions. The site has no REST endpoint for the schedule: the browser posts
/// to a page with a <c>next-action</c> id and receives the result in the React flight format.
/// </summary>
public sealed partial class KompasApi(HttpClient http, SupabaseAuth auth)
{
    private const string ActionPreferenceKey = "kompas.action.fetchHydrationBundle";

    private const string CookieName = "sb-captains-kompas-auth-token";

    private const string ActionPath = "/";

    /// <summary>
    /// Fetches whole collections such as "scheduleTemplates" or "scheduleEvents" in one request, the way the
    /// site hydrates its client store. Rows stored as a <c>spec</c> JSON column are unwrapped so each element
    /// is the row's own object. The server action id changes with every site deployment, so it is never
    /// built in: it is discovered from the site on first use, cached, and discovered again when rejected.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<JsonElement>>> FetchCollectionsAsync(
        params string[] collections)
    {
        string session = await auth.GetSessionJsonAsync();
        string actionId = Preferences.Default.Get(ActionPreferenceKey, "");
        if (actionId.Length == 0)
        {
            actionId = await DiscoverActionIdAsync(session);
            Preferences.Default.Set(ActionPreferenceKey, actionId);
        }

        try
        {
            return await CallAsync(actionId, session, collections);
        }
        catch (ActionNotFoundException)
        {
            actionId = await DiscoverActionIdAsync(session);
            Preferences.Default.Set(ActionPreferenceKey, actionId);
            return await CallAsync(actionId, session, collections);
        }
    }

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

    private async Task<IReadOnlyDictionary<string, IReadOnlyList<JsonElement>>> CallAsync(
        string actionId, string session, string[] collections)
    {
        string arguments = JsonSerializer.Serialize(new[]
        {
            new { candidates = false, collections, dicts = Array.Empty<string>(), lists = Array.Empty<string>() }
        });
        using HttpRequestMessage request = new(HttpMethod.Post, ActionPath)
        {
            Content = new StringContent(arguments, Encoding.UTF8, "text/plain")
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

        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentType?.MediaType != "text/x-component")
        {
            throw new AuthRequiredException("Сессия отклонена сервером, войдите снова");
        }

        return UnwrapBundle(ParseFlight(body), collections);
    }

    /// <summary>
    /// Finds the current id of the fetchHydrationBundle action by scanning the site's public script chunks.
    /// </summary>
    private async Task<string> DiscoverActionIdAsync(string session)
    {
        string page = await GetStringAsync(ActionPath, session);
        Match runtime = RuntimeChunkRegex().Match(page);
        if (!runtime.Success)
        {
            throw new KompasApiException("Не удалось определить версию сайта");
        }

        string runtimeScript = await GetStringAsync(runtime.Value, session);
        foreach (Match chunk in LazyChunkRegex().Matches(runtimeScript))
        {
            string script = await GetStringAsync(
                $"/_next/static/chunks/{chunk.Groups[1].Value}.{chunk.Groups[2].Value}.js", session);
            Match action = HydrationActionRegex().Match(script);
            if (action.Success)
            {
                return action.Groups[1].Value;
            }
        }

        throw new KompasApiException("Не удалось определить версию сайта");
    }

    private async Task<string> GetStringAsync(string path, string session)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, path);
        request.Headers.Add("Cookie", $"{CookieName}={CookieValue(session)}");
        using HttpResponseMessage response = await http.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }

    [GeneratedRegex(@"/_next/static/chunks/webpack-[0-9a-f]+\.js")]
    private static partial Regex RuntimeChunkRegex();

    [GeneratedRegex(@"(\d+):""([0-9a-f]{16})""")]
    private static partial Regex LazyChunkRegex();

    [GeneratedRegex(@"createServerReference\)\(""([0-9a-f]{40,})""[^)]*""fetchHydrationBundle""\)")]
    private static partial Regex HydrationActionRegex();
}
