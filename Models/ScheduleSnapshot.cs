namespace CaptainsKompasSchedule.Models;

/// <summary>
/// The raw schedule data kept for offline use. Weeks are expanded from it on demand.
/// </summary>
public sealed class ScheduleSnapshot
{
    public DateTimeOffset? LastSyncedAt { get; set; }

    public List<ScheduleTemplate> Templates { get; set; } = [];

    public List<RemoteEvent> Events { get; set; } = [];
}
