using CaptainsKompasSchedule.Models;

namespace CaptainsKompasSchedule.Services;

/// <summary>
/// Used on platforms that have no calendar implementation yet.
/// </summary>
public sealed class UnsupportedCalendarSync : ICalendarSync
{
    public bool IsSupported => false;

    public Task<int> ReplaceEventsAsync(IReadOnlyList<ScheduleEvent> events) =>
        throw new PlatformNotSupportedException("Calendar sync is not available on this platform");

    public Task RemoveAsync() => Task.CompletedTask;
}
