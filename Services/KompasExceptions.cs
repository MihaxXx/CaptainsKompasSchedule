namespace CaptainsKompasSchedule.Services;

public class KompasApiException(string message) : Exception(message);

/// <summary>
/// The stored session is missing, expired beyond refresh, or was rejected by the server.
/// </summary>
public sealed class AuthRequiredException(string message) : KompasApiException(message);

/// <summary>
/// The server no longer knows the cached server action id, which changes when the site is redeployed.
/// </summary>
public sealed class ActionNotFoundException() : KompasApiException("Server action not found");
