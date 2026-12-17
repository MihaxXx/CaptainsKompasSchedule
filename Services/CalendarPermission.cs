namespace CaptainsKompasSchedule.Services;

/// <summary>
/// Handles the calendar permissions through MAUI Essentials.
/// </summary>
public static class CalendarPermission
{
    /// <summary>
    /// True when read and write access are both already granted. Never shows a prompt, so it is safe to call
    /// from background work.
    /// </summary>
    public static async Task<bool> IsGrantedAsync() =>
        await Permissions.CheckStatusAsync<Permissions.CalendarRead>() == PermissionStatus.Granted
        && await Permissions.CheckStatusAsync<Permissions.CalendarWrite>() == PermissionStatus.Granted;

    /// <summary>
    /// Returns true when both read and write access are granted, asking the user for whichever is missing.
    /// Must be called from the UI thread.
    /// </summary>
    public static async Task<bool> EnsureAsync() =>
        await EnsureAsync<Permissions.CalendarRead>() & await EnsureAsync<Permissions.CalendarWrite>();

    private static async Task<bool> EnsureAsync<T>()
        where T : Permissions.BasePermission, new()
    {
        PermissionStatus status = await Permissions.CheckStatusAsync<T>();
        if (status != PermissionStatus.Granted)
        {
            status = await Permissions.RequestAsync<T>();
        }

        return status == PermissionStatus.Granted;
    }
}
