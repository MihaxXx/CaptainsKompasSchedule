using System.Security.Cryptography;
using System.Text;
using CaptainsKompasSchedule.Models;

namespace CaptainsKompasSchedule.Services;

/// <summary>
/// Builds an iCalendar file that Google Calendar (and any other calendar) can import.
/// </summary>
public static class IcsExporter
{
    public static string Build(IEnumerable<ScheduleEvent> events)
    {
        StringBuilder builder = new();
        builder.Append("BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//CaptainsKompasSchedule//RU\r\nCALSCALE:GREGORIAN\r\n");
        DateTimeOffset stamp = DateTimeOffset.UtcNow;

        foreach (ScheduleEvent item in events)
        {
            builder.Append("BEGIN:VEVENT\r\n");
            builder.Append($"UID:{StableId(item)}@captains-kompas-schedule\r\n");
            builder.Append($"DTSTAMP:{Format(stamp)}\r\n");
            builder.Append($"DTSTART:{Format(item.Start)}\r\n");
            builder.Append($"DTEND:{Format(item.End)}\r\n");
            builder.Append($"SUMMARY:{Escape(item.Title)}\r\n");
            if (item.Room.Length > 0)
            {
                builder.Append($"LOCATION:{Escape(item.Room)}\r\n");
            }

            string description = string.Join(
                "\\n", new[] { item.Teacher, item.Format }.Where(part => part.Length > 0).Select(Escape));
            if (description.Length > 0)
            {
                builder.Append($"DESCRIPTION:{description}\r\n");
            }

            builder.Append("END:VEVENT\r\n");
        }

        builder.Append("END:VCALENDAR\r\n");
        return builder.ToString();
    }

    private static string Format(DateTimeOffset value) => value.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'");

    private static string Escape(string value) => value
        .Replace("\\", "\\\\")
        .Replace(";", "\\;")
        .Replace(",", "\\,")
        .Replace("\n", "\\n");

    private static string StableId(ScheduleEvent item)
    {
        byte[] hash = SHA1.HashData(Encoding.UTF8.GetBytes(item.Key));
        return Convert.ToHexString(hash);
    }
}
