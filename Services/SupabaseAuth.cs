using System.Net;
using System.Text;
using System.Text.Json;

namespace CaptainsKompasSchedule.Services;

/// <summary>
/// Signs in with the site's Supabase password login. The password is only sent once and never stored; the
/// resulting session (which holds the refresh token) is kept in the platform secure storage.
/// </summary>
public sealed class SupabaseAuth(HttpClient http)
{
    /// <summary>
    /// The public client key every browser receives from the site; it is not a secret.
    /// </summary>
    private const string PublishableKey = "sb_publishable_YTDbgTgsxVxJagUCCC98kD_vJVVTQmF";

    private const string SessionKey = "kompas.session";

    private static readonly TimeSpan _refreshMargin = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan _logoutTimeout = TimeSpan.FromSeconds(5);

    public async Task<bool> HasSessionAsync() => await SecureStorage.Default.GetAsync(SessionKey) is not null;

    /// <summary>
    /// The email of the signed-in site user, or null when there is no session or it carries none.
    /// </summary>
    public async Task<string?> GetEmailAsync()
    {
        string? stored = await SecureStorage.Default.GetAsync(SessionKey);
        if (stored is null)
        {
            return null;
        }

        using JsonDocument document = JsonDocument.Parse(stored);
        return document.RootElement.TryGetProperty("user", out JsonElement user)
            && user.TryGetProperty("email", out JsonElement email)
                ? email.GetString()
                : null;
    }

    public async Task SignInAsync(string email, string password)
    {
        string body = JsonSerializer.Serialize(new { email, password });
        string session = await RequestSessionAsync("password", body);
        await SecureStorage.Default.SetAsync(SessionKey, session);
    }

    /// <summary>
    /// Forgets the session on the device at once, then asks the server to revoke it so a copied token stops
    /// working. The revoke is best effort: offline, or after a timeout, the local sign-out still stands.
    /// </summary>
    public async Task SignOutAsync()
    {
        string? stored = await SecureStorage.Default.GetAsync(SessionKey);
        SecureStorage.Default.Remove(SessionKey);
        if (stored is null)
        {
            return;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(stored);
            string accessToken = document.RootElement.GetProperty("access_token").GetString() ?? "";
            using HttpRequestMessage request = new(HttpMethod.Post, "/auth/v1/logout?scope=local");
            request.Headers.Add("apikey", PublishableKey);
            request.Headers.Add("Authorization", $"Bearer {accessToken}");
            using CancellationTokenSource timeout = new(_logoutTimeout);
            using HttpResponseMessage response = await http.SendAsync(request, timeout.Token);
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException
            or JsonException or KeyNotFoundException)
        {
        }
    }

    /// <summary>
    /// Returns the session JSON exactly as the site keeps it in its auth cookie, refreshing it when it is
    /// about to expire.
    /// </summary>
    public async Task<string> GetSessionJsonAsync()
    {
        string? stored = await SecureStorage.Default.GetAsync(SessionKey);
        if (stored is null)
        {
            throw new AuthRequiredException("Требуется вход");
        }

        using JsonDocument document = JsonDocument.Parse(stored);
        long expiresAt = document.RootElement.GetProperty("expires_at").GetInt64();
        if (DateTimeOffset.FromUnixTimeSeconds(expiresAt) - DateTimeOffset.UtcNow > _refreshMargin)
        {
            return stored;
        }

        string refreshToken = document.RootElement.GetProperty("refresh_token").GetString() ?? "";
        string refreshed = await RequestSessionAsync(
            "refresh_token", JsonSerializer.Serialize(new { refresh_token = refreshToken }));
        await SecureStorage.Default.SetAsync(SessionKey, refreshed);
        return refreshed;
    }

    private async Task<string> RequestSessionAsync(string grantType, string body)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, $"/auth/v1/token?grant_type={grantType}")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        request.Headers.Add("apikey", PublishableKey);
        request.Headers.Add("Authorization", $"Bearer {PublishableKey}");

        using HttpResponseMessage response = await http.SendAsync(request);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized
            or HttpStatusCode.UnprocessableEntity)
        {
            throw new AuthRequiredException(
                grantType == "password" ? "Неверная почта или пароль" : "Сессия истекла, войдите снова");
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }
}
