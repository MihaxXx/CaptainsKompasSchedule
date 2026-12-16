namespace CaptainsKompasSchedule.Models;

/// <summary>
/// One calendar entry of the schedule. Times carry the Moscow offset the site shows them in.
/// <paramref name="Group"/> is the <see cref="GroupChoice.Key"/> the entry was built for. The optional
/// properties carry what the site's lesson dialog lists beyond the basics.
/// </summary>
public sealed record ScheduleEvent(
    string Group,
    string Title,
    DateTimeOffset Start,
    DateTimeOffset End,
    string Teacher,
    string Room,
    EventKind Kind,
    string Format)
{
    public string Key => $"{Group}|{Start:O}|{Title}";

    public string GroupDisplay => GroupChoice.FromKey(Group).Display;

    /// <summary>
    /// Free notes from the title, such as "с 17.09".
    /// </summary>
    public string Extra { get; init; } = "";

    public string Course { get; init; } = "";

    public string Creator { get; init; } = "";

    /// <summary>
    /// Who the entry is shared with: "course", "private" or anything else for everyone.
    /// </summary>
    public string Visibility { get; init; } = "";

    /// <summary>
    /// The invitation state of a meeting: "pending", "accepted", "declined" or empty.
    /// </summary>
    public string Status { get; init; } = "";

    public string Note { get; init; } = "";

    public IReadOnlyList<string> Participants { get; init; } = [];
}
