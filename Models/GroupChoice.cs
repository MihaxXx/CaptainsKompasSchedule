using System.Text.RegularExpressions;

namespace CaptainsKompasSchedule.Models;

/// <summary>
/// A course and study group as the site stores them ("1 курс", "Группа 1").
/// </summary>
public sealed partial record GroupChoice(string Course, string Group)
{
    public string Key => $"{Course}|{Group}";

    /// <summary>
    /// "Курс 1 · Группа 1": the site's "1 курс" is rewritten so both parts read word first and capitalised.
    /// </summary>
    public string Display => $"{CourseTitle(Course)} · {Group}";

    public static string CourseTitle(string course) =>
        CourseRegex().Match(course) is { Success: true } match ? $"Курс {match.Groups[1].Value}" : course;

    /// <summary>
    /// Rebuilds the choice from <see cref="Key"/>.
    /// </summary>
    public static GroupChoice FromKey(string key)
    {
        string[] parts = key.Split('|');
        return new GroupChoice(parts[0], parts.Length > 1 ? parts[1] : "");
    }

    [GeneratedRegex(@"^(\d+)\s*курс$", RegexOptions.IgnoreCase)]
    private static partial Regex CourseRegex();
}
