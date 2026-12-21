namespace CaptainsKompasSchedule.Models;

/// <summary>
/// What a schedule is about besides a group: a teacher or a room.
/// </summary>
public enum ResourceKind
{
    Teacher,
    Room
}

/// <summary>
/// One lesson as a teacher or room sees it. Lessons several groups attend at once are merged into one, with
/// the groups listed by their <see cref="GroupChoice.Display"/>.
/// </summary>
public sealed class IndexedLesson
{
    public DateTimeOffset Start { get; set; }

    public DateTimeOffset End { get; set; }

    public string Title { get; set; } = "";

    public string Room { get; set; } = "";

    public List<string> Teachers { get; set; } = [];

    public List<string> Groups { get; set; } = [];

    public EventKind Kind { get; set; }

    public string Format { get; set; } = "";

    public string Extra { get; set; } = "";
}

/// <summary>
/// The schedule of every teacher and room, rebuilt from the full schedule data and kept for offline use.
/// <see cref="Fingerprint"/> identifies the data it was built from.
/// </summary>
public sealed class ResourceIndex
{
    public string Fingerprint { get; set; } = "";

    public DateTimeOffset BuiltAt { get; set; }

    public List<IndexedLesson> Lessons { get; set; } = [];

    public IReadOnlyList<string> Names(ResourceKind kind) =>
        [.. Lessons.SelectMany(lesson => Of(lesson, kind)).Distinct().Order(StringComparer.CurrentCulture)];

    /// <summary>
    /// The lessons of one teacher or room that start from <paramref name="from"/> (inclusive) to
    /// <paramref name="to"/> (exclusive), ordered by start time.
    /// </summary>
    public IReadOnlyList<IndexedLesson> For(ResourceKind kind, string name, DateTimeOffset from, DateTimeOffset to) =>
        [.. Lessons.Where(lesson => lesson.Start >= from && lesson.Start < to && Of(lesson, kind).Contains(name))
            .OrderBy(lesson => lesson.Start)];

    private static IEnumerable<string> Of(IndexedLesson lesson, ResourceKind kind) =>
        kind == ResourceKind.Teacher ? lesson.Teachers : lesson.Room.Length > 0 ? [lesson.Room] : [];
}
