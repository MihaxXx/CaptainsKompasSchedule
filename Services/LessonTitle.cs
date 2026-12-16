using System.Text.RegularExpressions;

namespace CaptainsKompasSchedule.Services;

/// <summary>
/// Splits the free-text lesson title the site stores, such as
/// "Digital-маркетинг (лекция). Яценко В.А. Ауд. 404 (с 17.09)", into subject, teachers, room and format.
/// </summary>
public static partial class LessonTitle
{
    public sealed record Parts(string Subject, string Teacher, string Room, string Format, string Extra);

    public static Parts Parse(string raw)
    {
        string text = raw;

        string format = "";
        Match formatMatch = FormatRegex().Match(text);
        if (formatMatch.Success)
        {
            format = NormalizeFormat(formatMatch.Groups[1].Value);
            text = text.Replace(formatMatch.Value, " ");
        }

        List<string> notes = [];
        foreach (Regex noteRegex in new[] { DateNoteRegex(), SinceRegex() })
        {
            foreach (Match note in noteRegex.Matches(text))
            {
                string cleaned = Regex.Replace(note.Value, @"[()/]", " ").Trim(' ', '.', ',');
                cleaned = Regex.Replace(cleaned, @"\s+", " ");
                if (cleaned.Length > 0 && !notes.Contains(cleaned))
                {
                    notes.Add(cleaned);
                }
            }

            text = noteRegex.Replace(text, " ");
        }

        string room = "";
        Match roomMatch = RoomRegex().Match(text);
        if (roomMatch.Success)
        {
            room = $"Ауд. {roomMatch.Groups[1].Value}";
            text = text.Replace(roomMatch.Value, " ");
        }
        else if (CountedRoomRegex().Match(text) is { Success: true } counted)
        {
            room = $"Ауд. {counted.Groups[1].Value}";
            text = text.Replace(counted.Value, " ");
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
        subject = subject.Length >= 3 ? SentenceCase(subject) : raw.Trim();
        return new Parts(subject, string.Join(", ", teachers), room, format, string.Join(" · ", notes));
    }

    private static string NormalizeFormat(string value)
    {
        string compact = Regex.Replace(value, @"\s+", "").ToLowerInvariant();
        return compact switch
        {
            "лекция+практика" => "Лекция + практика",
            "лекция" => "Лекция",
            "практика" => "Практика",
            _ => "Практикум"
        };
    }

    private static string SentenceCase(string value)
    {
        bool isAllCaps = value.Any(char.IsLetter) && value == value.ToUpperInvariant();
        return isAllCaps ? char.ToUpperInvariant(value[0]) + value[1..].ToLowerInvariant() : value;
    }

    [GeneratedRegex(@"\(\s*(лекция\s*\+\s*практика|лекция|практика|практикум)\s*\)", RegexOptions.IgnoreCase)]
    private static partial Regex FormatRegex();

    [GeneratedRegex(@"\(([^)]*(?:\d{2}\.\d{2}|предзащит)[^)]*)\)", RegexOptions.IgnoreCase)]
    private static partial Regex DateNoteRegex();

    [GeneratedRegex(@"(?:^|[\s/])с\s+\d{2}\.\d{2}\.?(?:\s+по\s+\d{2}\.\d{2}\.?)?/?", RegexOptions.IgnoreCase)]
    private static partial Regex SinceRegex();

    [GeneratedRegex(@"Ауд\.?\s*(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex RoomRegex();

    [GeneratedRegex(@"[,\s]*(\d+)\s*ауд\.?(?![а-яё])", RegexOptions.IgnoreCase)]
    private static partial Regex CountedRoomRegex();

    [GeneratedRegex(@"MTS\s*Link|Яндекс\s*Телемост|Телемост|Zoom|Google\s*Meet|онлайн|online", RegexOptions.IgnoreCase)]
    private static partial Regex OnlineRegex();

    [GeneratedRegex(@"([А-ЯЁ][а-яё]+)\s*([А-ЯЁ])[.,](?:\s*([А-ЯЁ])(?:\.|(?=\s|$)))?")]
    private static partial Regex TeacherRegex();
}
