using System.Text.RegularExpressions;

namespace CaptainsKompasSchedule.Services;

/// <summary>
/// Splits the free-text lesson title the site stores, such as
/// "Digital-маркетинг (лекция). Яценко В.А. Ауд. 404 (с 17.09)", into subject, teachers and room.
/// </summary>
public static partial class LessonTitle
{
    public sealed record Parts(string Subject, string Teacher, string Room);

    public static Parts Parse(string raw)
    {
        string text = DateNoteRegex().Replace(raw, " ");
        text = SinceRegex().Replace(text, " ");

        string room = "";
        Match roomMatch = RoomRegex().Match(text);
        if (roomMatch.Success)
        {
            room = $"Ауд. {roomMatch.Groups[1].Value}";
            text = text.Replace(roomMatch.Value, " ");
        }
        else if (OnlineRegex().IsMatch(text))
        {
            room = "онлайн";
            text = OnlineRegex().Replace(text, " ");
        }

        List<string> teachers = [];
        foreach (Match teacher in TeacherRegex().Matches(text))
        {
            string initials = teacher.Groups[3].Success
                ? $"{teacher.Groups[2].Value}.{teacher.Groups[3].Value}."
                : $"{teacher.Groups[2].Value}.";
            teachers.Add($"{teacher.Groups[1].Value} {initials}");
        }

        text = TeacherRegex().Replace(text, " ");
        string subject = Regex.Replace(text, @"\s+", " ").Trim(' ', '.', ',', ';', '/', '-');
        return new Parts(subject.Length >= 3 ? subject : raw.Trim(), string.Join(", ", teachers), room);
    }

    [GeneratedRegex(@"\(([^)]*(?:\d{2}\.\d{2}|предзащит)[^)]*)\)", RegexOptions.IgnoreCase)]
    private static partial Regex DateNoteRegex();

    [GeneratedRegex(@"(?:^|[\s/])с\s+\d{2}\.\d{2}\.?(?:\s+по\s+\d{2}\.\d{2}\.?)?/?", RegexOptions.IgnoreCase)]
    private static partial Regex SinceRegex();

    [GeneratedRegex(@"Ауд\.?\s*(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex RoomRegex();

    [GeneratedRegex(@"MTS\s*Link|онлайн|online", RegexOptions.IgnoreCase)]
    private static partial Regex OnlineRegex();

    [GeneratedRegex(@"([А-ЯЁ][а-яё]+)\s*([А-ЯЁ])[.,](?:\s*([А-ЯЁ])(?:\.|(?=\s|$)))?")]
    private static partial Regex TeacherRegex();
}
