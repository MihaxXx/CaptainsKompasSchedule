using System.Text.Json;
using System.Text.RegularExpressions;

namespace CaptainsKompasSchedule.Models;

/// <summary>
/// The only parts of the site's student roster the app keeps: the signed-in student's course, study group
/// and karate holder group. Other students' rows are never stored.
/// </summary>
public sealed partial class StudentProfile
{
    public string Course { get; set; } = "";

    public string Group { get; set; } = "";

    public string HolderGroup { get; set; } = "";

    public GroupChoice Choice => new(Course, Group);

    /// <summary>
    /// Reads a roster row and derives the study group the way the site does: an explicit study group wins,
    /// then the first-year pedagogy direction, then the holder group of the second year.
    /// </summary>
    public static StudentProfile? From(JsonElement row)
    {
        string course = Text(row, "course");
        if (course.Length == 0)
        {
            return null;
        }

        string holderGroup = Text(row, "holderGroup");
        return new StudentProfile
        {
            Course = course,
            Group = StudyGroup(course, Text(row, "studyGroup"), Text(row, "direction"), holderGroup),
            HolderGroup = holderGroup
        };
    }

    public static string Normalize(string value) =>
        value.Trim().ToLower(System.Globalization.CultureInfo.GetCultureInfo("ru-RU")).Replace('ё', 'е');

    private static string StudyGroup(string course, string studyGroup, string direction, string holderGroup)
    {
        if (studyGroup.Length > 0)
        {
            return studyGroup;
        }

        if (course == "1 курс" && PedagogyRegex().IsMatch(direction))
        {
            return "Группа П";
        }

        string letters = LettersOnlyRegex().Replace(holderGroup.ToLowerInvariant(), "");
        return course == "2 курс" && letters is "мпуть" or "искры" ? "Группа 2" : "Группа 1";
    }

    private static string Text(JsonElement row, string name) =>
        row.ValueKind == JsonValueKind.Object
        && row.TryGetProperty(name, out JsonElement value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()!.Trim()
            : "";

    [GeneratedRegex("педагог", RegexOptions.IgnoreCase)]
    private static partial Regex PedagogyRegex();

    [GeneratedRegex("[^а-яёa-z]")]
    private static partial Regex LettersOnlyRegex();
}
