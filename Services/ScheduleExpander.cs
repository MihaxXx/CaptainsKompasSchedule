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

    private const int AheadDays = 180;

    private const int MaxYears = 2;

    private static readonly TimeSpan _moscowOffset = TimeSpan.FromHours(3);

    /// <summary>
    /// Returns the entries of the given course and group on dates from <paramref name="from"/> (inclusive) to
    /// <paramref name="to"/> (exclusive), ordered by start time.
    /// </summary>
    public static IReadOnlyList<ScheduleEvent> Expand(
        ScheduleSnapshot snapshot, GroupChoice choice, DateOnly from, DateOnly to)
    {
        string? holderGroup = snapshot.Profile is { HolderGroup.Length: > 0 } profile && profile.Choice == choice
            ? StudentProfile.Normalize(profile.HolderGroup)
            : null;

        List<ScheduleEvent> result = [];
        for (DateOnly date = from; date < to; date = date.AddDays(1))
        {
            foreach (ScheduleTemplate template in snapshot.Templates)
            {
                if (Occurs(template, snapshot.Templates, date) && IsForGroup(template, choice, holderGroup))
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
    /// The dates the data covers: from the earliest start of a template or event to the latest end of validity,
    /// with at least 180 days ahead of today. Nothing reaches more than two years back or ahead of today, so one
    /// stray date in the data cannot blow the range up.
    /// </summary>
    public static (DateOnly From, DateOnly To) CoveredRange(ScheduleSnapshot snapshot)
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        List<DateOnly> starts = [.. snapshot.Templates.Select(t => ParseDate(t.ValidFrom)).OfType<DateOnly>()];
        starts.AddRange(snapshot.Events.Select(e => ParseDate(e.StartIso)).OfType<DateOnly>());
        List<DateOnly> ends = [.. snapshot.Templates.Select(t => ParseDate(t.ValidUntil)).OfType<DateOnly>()];
        ends.AddRange(starts);

        DateOnly from = starts.Count > 0 ? DateOnly.FromDayNumber(Math.Min(today.DayNumber, starts.Min().DayNumber)) : today;
        DateOnly to = DateOnly.FromDayNumber(Math.Max(today.AddDays(AheadDays).DayNumber, ends.Count > 0 ? ends.Max().DayNumber + 1 : 0));
        DateOnly earliest = today.AddYears(-MaxYears);
        DateOnly latest = today.AddYears(MaxYears);
        return (from < earliest ? earliest : from, to > latest ? latest : to);
    }

    public static DateOnly StartOfWeek(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    private static DateOnly? ParseDate(string? iso) =>
        iso is { Length: >= 10 } && DateOnly.TryParseExact(iso[..10], "yyyy-MM-dd", out DateOnly date) ? date : null;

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

    /// <summary>
    /// "Нечётная" or "Чётная" for the Monday-based week starting at <paramref name="weekStart"/>.
    /// </summary>
    public static string WeekParity(ScheduleSnapshot snapshot, DateOnly weekStart)
    {
        string? anchor = snapshot.Templates.Select(t => t.ParityAnchor).FirstOrDefault(a => !string.IsNullOrEmpty(a));
        return ParityOf(weekStart, anchor) == "odd" ? "Нечётная" : "Чётная";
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

    /// <summary>
    /// Karate entries list the holder groups taking part; when the viewer's own holder group is known, only
    /// the entries that include it are shown, like on the site.
    /// </summary>
    private static bool IsForGroup(ScheduleTemplate template, GroupChoice choice, string? ownHolderGroup)
    {
        if (template.Course != choice.Course)
        {
            return false;
        }

        return template.HolderGroups is null
            ? template.Group == choice.Group
            : ownHolderGroup is null || template.HolderGroups.Any(g => StudentProfile.Normalize(g) == ownHolderGroup);
    }

    private static EventKind KindOf(ScheduleTemplate template, LessonTitle.Parts parts) => template.Category switch
    {
        KarateCategory => EventKind.Karate,
        "module" => EventKind.Module,
        "special" => EventKind.Event,
        _ => parts.Room == "онлайн" ? EventKind.Online : EventKind.Lesson
    };

    private static EventKind KindOf(RemoteEvent remote, string room) => remote.Kind switch
    {
        "meeting" or "mentor_meeting" => EventKind.Meeting,
        "personal" => EventKind.Personal,
        "lesson" => room == "онлайн" ? EventKind.Online : EventKind.Lesson,
        _ => EventKind.Event
    };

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
            parts.Room,
            KindOf(template, parts),
            parts.Format)
        {
            Extra = parts.Extra,
            Course = template.Course,
            Creator = choice.Display,
            Visibility = "course",
            Note = template.HolderGroups is { Count: > 0 } ? string.Join(", ", template.HolderGroups) : template.Group
        };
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

        LessonTitle.Parts parts = LessonTitle.Parse(remote.Title);
        string room = remote.Location?.Length > 0 ? remote.Location : parts.Room;
        return new ScheduleEvent(
            choice.Key,
            parts.Subject,
            start.ToOffset(_moscowOffset),
            end.ToOffset(_moscowOffset),
            parts.Teacher,
            room,
            KindOf(remote, room),
            parts.Format)
        {
            Extra = parts.Extra,
            Course = remote.Course ?? "",
            Creator = remote.OwnerName ?? "",
            Visibility = remote.Visibility ?? "",
            Status = remote.InviteStatus ?? "",
            Note = remote.Note ?? "",
            Participants = [.. new[] { remote.WithStudent, remote.WithMentor }.Where(p => !string.IsNullOrEmpty(p))!]
        };
    }
}
