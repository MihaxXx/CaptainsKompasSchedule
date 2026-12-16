namespace CaptainsKompasSchedule.Models;

/// <summary>
/// Everything stored for offline use.
/// </summary>
public sealed class ScheduleSnapshot
{
    public DateTimeOffset? LastSyncedAt { get; set; }

    public List<ScheduleEvent> Events { get; set; } = [];
}
