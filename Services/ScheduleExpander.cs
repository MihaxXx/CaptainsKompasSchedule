using System.Globalization;
using CaptainsKompasSchedule.Models;

namespace CaptainsKompasSchedule.Services;

/// <summary>
/// Turns the stored recurring templates and one-off events into concrete calendar entries, following the same
/// rules the site applies in its own schedule view.
/// </summary>
public static class ScheduleExpander
{
    private const string PairCategory = "pair";

    private const string KarateCategory = "karate";

    private static readonly TimeSpan _moscowOffset = TimeSpan.FromHours(3);

    /// <summary>
    /// Returns the entries of the given course and group on dates from <paramref name="from"/> (inclusive) to
    /// <paramref name="to"/> (exclusive), ordered by start time.
    /// </summary>
    public static IReadOnlyList<ScheduleEvent> Expand(
        ScheduleSnapshot snapshot, GroupChoice choice, DateOnly from, DateOnly to)
    {
        List<ScheduleEvent> result = [];
        for (DateOnly date = from; date < to; date = date.AddDays(1))
        {
            foreach (ScheduleTemplate template in snapshot.Templates)
            {
                if (Occurs(template, snapshot.Templates, date) && IsForGroup(template, choice))
                {
                    result.Add(FromTemplate(template, date, choice));
                }
            }
        }

        DateTimeOffset rangeStart = At(from, TimeOnly.MinValue);
        DateTimeOffset rangeEnd = At(to, TimeOnly.MinValue);
        foreach (RemoteEvent remote in snapshot.Events)
        {
            ScheduleEvent? entry = FromRemote(remote, choice);
            if (entry is not null && entry.Start >= rangeStart && entry.Start < rangeEnd)
            {
                result.Add(entry);
            }
        }

        return [.. result.OrderBy(e => e.Start).ThenBy(e => e.Title, StringComparer.CurrentCulture)];
    }

    /// <summary>
    /// The course and group pairs that have lessons still in effect on <paramref name="today"/>.
    /// </summary>
    public static IReadOnlyList<GroupChoice> Groups(ScheduleSnapshot snapshot, DateOnly today)
    {
        string iso = Iso(today);
        return
        [
            .. snapshot.Templates
                .Where(t => t.Category == PairCategory && t.Group.Length > 0 && t.Course.Length > 0)
                .Where(t => string.IsNullOrEmpty(t.ValidUntil) || string.CompareOrdinal(t.ValidUntil, iso) >= 0)
                .Select(t => new GroupChoice(t.Course, t.Group))
                .Distinct()
                .OrderBy(g => g.Course, StringComparer.CurrentCulture)
                .ThenBy(g => g.Group, StringComparer.CurrentCulture)
        ];
    }

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static DateTimeOffset At(DateOnly date, TimeOnly time) => new(date.ToDateTime(time), _moscowOffset);

    private static int AcademicYear(DateOnly date) => date.Month >= 7 ? date.Year : date.Year - 1;

    private static string ParityOf(DateOnly date, string? anchor)
    {
        if (!string.IsNullOrEmpty(anchor))
        {
            int days = date.DayNumber - DateOnly.ParseExact(anchor, "yyyy-MM-dd", CultureInfo.InvariantCulture).DayNumber;
            int weeks = (int)Math.Floor(days / 7.0);
            return weeks % 2 == 0 ? "odd" : "even";
        }

        return ISOWeek.GetWeekOfYear(date.ToDateTime(TimeOnly.MinValue)) % 2 == 1 ? "odd" : "even";
    }

    private static bool Occurs(ScheduleTemplate template, IReadOnlyList<ScheduleTemplate> all, DateOnly date)
    {
        int weekday = date.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)date.DayOfWeek;
        string iso = Iso(date);
        bool inRange = (string.IsNullOrEmpty(template.ValidFrom) || string.CompareOrdinal(iso, template.ValidFrom) >= 0)
            && (string.IsNullOrEmpty(template.ValidUntil) || string.CompareOrdinal(iso, template.ValidUntil) <= 0);

        return template.Weekday == weekday
            && inRange
            && (template.Parity == "all" || template.Parity == ParityOf(date, template.ParityAnchor))
            && (template.HolderGroups is null || template.HolderGroups.Count > 0)
            && !IsReplacedByKarateDistribution(template, all, date);
    }

    private static bool IsReplacedByKarateDistribution(
        ScheduleTemplate template, IReadOnlyList<ScheduleTemplate> all, DateOnly date)
    {
        if (template.Category != KarateCategory || template.HolderGroups is not null || template.KarateEvent)
        {
            return false;
        }

        int year = AcademicYear(date);
        string yearStart = $"{year}-07-01";
        string iso = Iso(date);
        return all.Any(t => t.Category == KarateCategory
            && t.Course == template.Course
            && t.HolderGroups is not null
            && !string.IsNullOrEmpty(t.ValidFrom)
            && string.CompareOrdinal(t.ValidFrom, yearStart) >= 0
            && string.CompareOrdinal(t.ValidFrom, iso) <= 0);
    }

    private static bool IsForGroup(ScheduleTemplate template, GroupChoice choice) =>
        template.Course == choice.Course && (template.HolderGroups is not null || template.Group == choice.Group);

    private static ScheduleEvent FromTemplate(ScheduleTemplate template, DateOnly date, GroupChoice choice)
    {
        LessonTitle.Parts parts = LessonTitle.Parse(template.Title);
        string title = template.HolderGroups is { Count: > 0 }
            ? $"{parts.Subject} · {string.Join(", ", template.HolderGroups)}"
            : parts.Subject;

        return new ScheduleEvent(
            choice.Key,
            title,
            At(date, TimeOnly.ParseExact(template.Start, "HH:mm", CultureInfo.InvariantCulture)),
            At(date, TimeOnly.ParseExact(template.End, "HH:mm", CultureInfo.InvariantCulture)),
            parts.Teacher,
            parts.Room);
    }

    private static ScheduleEvent? FromRemote(RemoteEvent remote, GroupChoice choice)
    {
        bool isForCourse = string.IsNullOrEmpty(remote.Course) || remote.Course == choice.Course;
        if (!isForCourse || remote.InviteStatus == "declined"
            || !DateTimeOffset.TryParse(remote.StartIso, CultureInfo.InvariantCulture, out DateTimeOffset start)
            || !DateTimeOffset.TryParse(remote.EndIso, CultureInfo.InvariantCulture, out DateTimeOffset end)
            || end <= start)
        {
            return null;
        }

        return new ScheduleEvent(
            choice.Key,
            remote.Title,
            start.ToOffset(_moscowOffset),
            end.ToOffset(_moscowOffset),
            "",
            remote.Location ?? "");
    }
}
