namespace CaptainsKompasSchedule.Models;

/// <summary>
/// One calendar entry of the schedule. Times carry the Moscow offset the site shows them in.
/// </summary>
public sealed record ScheduleEvent(
    string Group,
    string Title,
    DateTimeOffset Start,
    DateTimeOffset End,
    string Teacher,
    string Room)
{
    public string Key => $"{Group}|{Start:O}|{Title}";

    public string TimeRange => $"{Start:HH:mm}–{End:HH:mm}";

    public string Details => string.Join(" · ", new[] { Teacher, Room }.Where(s => s.Length > 0));
}
