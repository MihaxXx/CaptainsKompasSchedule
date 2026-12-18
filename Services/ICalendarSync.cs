using CaptainsKompasSchedule.Models;

namespace CaptainsKompasSchedule.Services;

/// <summary>
/// Writes the schedule into the device's own calendar. MAUI has no calendar API, so each platform supplies an
/// implementation; permissions are handled separately by <see cref="CalendarPermission"/>.
/// </summary>
public interface ICalendarSync
{
    bool IsSupported { get; }

    /// <summary>
    /// Replaces everything the app wrote to its own calendar earlier with <paramref name="events"/>, creating
    /// the calendar when it does not exist. Entries of other calendars are never touched. Returns the number
    /// of entries written.
    /// </summary>
    Task<int> ReplaceEventsAsync(IReadOnlyList<ScheduleEvent> events);

    /// <summary>
    /// Deletes the app's calendar and everything in it from the device. Does nothing when there is none.
    /// </summary>
    Task RemoveAsync();
}
