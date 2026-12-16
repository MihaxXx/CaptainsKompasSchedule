namespace CaptainsKompasSchedule.Models;

/// <summary>
/// The raw schedule data kept for offline use. Weeks are expanded from it on demand.
/// </summary>
public sealed class ScheduleSnapshot
{
    public DateTimeOffset? LastSyncedAt { get; set; }

    public List<ScheduleTemplate> Templates { get; set; } = [];

    public List<RemoteEvent> Events { get; set; } = [];

    /// <summary>
    /// The signed-in student's own course and group, or null when the site did not reveal them.
    /// </summary>
    public StudentProfile? Profile { get; set; }
}
