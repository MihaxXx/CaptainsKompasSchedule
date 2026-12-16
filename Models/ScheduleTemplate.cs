namespace CaptainsKompasSchedule.Models;

/// <summary>
/// A recurring lesson as stored by the site: it repeats on <see cref="Weekday"/> between
/// <see cref="ValidFrom"/> and <see cref="ValidUntil"/>. Dates are "yyyy-MM-dd", times are "HH:mm" Moscow time.
/// </summary>
public sealed class ScheduleTemplate
{
    public string Id { get; set; } = "";

    public string Course { get; set; } = "";

    public string Group { get; set; } = "";

    public string Category { get; set; } = "";

    public string Title { get; set; } = "";

    /// <summary>
    /// 1 for Monday through 7 for Sunday.
    /// </summary>
    public int Weekday { get; set; }

    /// <summary>
    /// "all", "odd" or "even".
    /// </summary>
    public string Parity { get; set; } = "all";

    public string? ParityAnchor { get; set; }

    public string? ValidFrom { get; set; }

    public string? ValidUntil { get; set; }

    public string Start { get; set; } = "";

    public string End { get; set; } = "";

    public List<string>? HolderGroups { get; set; }

    public bool KarateEvent { get; set; }
}
