using CaptainsKompasSchedule.Models;
using CaptainsKompasSchedule.Services;
using EventKit;
using Foundation;
using UIKit;

namespace CaptainsKompasSchedule;

/// <summary>
/// Keeps the schedule in a calendar of its own through EventKit. The calendar is created in the device's local
/// source when there is one, so it is not uploaded to an online account. EventKit has no read-only flag for
/// calendars the app owns, so users can edit these entries; every sync replaces them anyway. The caller must
/// already hold calendar permission, which <see cref="CalendarPermission"/> obtains.
/// </summary>
public sealed class IosCalendarSync : ICalendarSync
{
    private const string CalendarTitle = "Расписание";

    private const string TimeZoneName = "Europe/Moscow";

    private static readonly TimeSpan _pastWindow = TimeSpan.FromDays(730);

    private static readonly TimeSpan _futureWindow = TimeSpan.FromDays(730);

    private readonly EKEventStore store = new();

    public bool IsSupported => true;

    public Task<int> ReplaceEventsAsync(IReadOnlyList<ScheduleEvent> events) => Task.Run(() => Replace(events));

    public Task RemoveAsync() => Task.Run(() =>
    {
        EKCalendar? existing = store.GetCalendars(EKEntityType.Event).FirstOrDefault(calendar => calendar.Title == CalendarTitle);
        if (existing is not null)
        {
            bool removed = store.RemoveCalendar(existing, true, out NSError error);
            ThrowIfFailed(removed, error);
        }
    });

    private static NSDate ToDate(DateTimeOffset value) => (NSDate)value.UtcDateTime;

    private static void ThrowIfFailed(bool succeeded, NSError error)
    {
        if (!succeeded)
        {
            throw new InvalidOperationException(error.LocalizedDescription ?? "Calendar operation failed");
        }
    }

    private int Replace(IReadOnlyList<ScheduleEvent> events)
    {
        EKCalendar calendar = FindOrCreateCalendar();
        RemoveExisting(calendar);

        foreach (ScheduleEvent item in events)
        {
            EKEvent entry = EKEvent.FromStore(store);
            entry.Calendar = calendar;
            entry.Title = item.Title;
            entry.StartDate = ToDate(item.Start);
            entry.EndDate = ToDate(item.End);
            entry.TimeZone = NSTimeZone.FromName(TimeZoneName);
            if (item.Room.Length > 0)
            {
                entry.Location = item.Room;
            }

            string notes = string.Join("\n", new[] { item.Teacher, item.Format }.Where(part => part.Length > 0));
            if (notes.Length > 0)
            {
                entry.Notes = notes;
            }

            bool saved = store.SaveEvent(entry, EKSpan.ThisEvent, false, out NSError error);
            ThrowIfFailed(saved, error);
        }

        bool committed = store.Commit(out NSError commitError);
        ThrowIfFailed(committed, commitError);
        return events.Count;
    }

    private void RemoveExisting(EKCalendar calendar)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        NSPredicate predicate = store.PredicateForEvents(ToDate(now - _pastWindow), ToDate(now + _futureWindow), [calendar]);
        foreach (EKEvent existing in store.EventsMatching(predicate))
        {
            bool removed = store.RemoveEvent(existing, EKSpan.ThisEvent, false, out NSError error);
            ThrowIfFailed(removed, error);
        }
    }

    private EKCalendar FindOrCreateCalendar()
    {
        EKCalendar? existing = store.GetCalendars(EKEntityType.Event)
            .FirstOrDefault(calendar => calendar.Title == CalendarTitle);
        if (existing is not null)
        {
            return existing;
        }

        EKSource? source = store.Sources.FirstOrDefault(s => s.SourceType == EKSourceType.Local)
            ?? store.DefaultCalendarForNewEvents?.Source;
        if (source is null)
        {
            throw new InvalidOperationException("No calendar source is available on this device");
        }

        EKCalendar created = EKCalendar.Create(EKEntityType.Event, store);
        created.Title = CalendarTitle;
        created.Source = source;
        created.CGColor = UIColor.FromRGB(0xEA, 0x58, 0x2E).CGColor;

        bool saved = store.SaveCalendar(created, true, out NSError error);
        ThrowIfFailed(saved, error);
        return created;
    }
}
