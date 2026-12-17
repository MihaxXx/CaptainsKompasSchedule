using Android.Content;
using Android.Database;
using Android.Provider;
using CaptainsKompasSchedule.Models;
using CaptainsKompasSchedule.Services;

namespace CaptainsKompasSchedule;

/// <summary>
/// Keeps the schedule in a calendar of its own on the device. The calendar belongs to a local account named
/// after the app, so it shows up in every calendar app, can be hidden or deleted by the user, and is never
/// mixed with the entries of the user's other calendars. It is not uploaded to any online account. The calendar
/// is read-only for calendar apps, because every sync replaces its contents and an edit would be lost; the app
/// itself writes through the sync-adapter route, which ignores the access level.
/// </summary>
public sealed class AndroidCalendarSync : ICalendarSync
{
    private const string AccountName = "Расписание";

    private const string CalendarTimeZone = "Europe/Moscow";

    private const int ReadOnlyAccessLevel = 200;

    private const int BatchSize = 100;

    public bool IsSupported => true;

    public Task<int> ReplaceEventsAsync(IReadOnlyList<ScheduleEvent> events) => Task.Run(() => Replace(events));

    private static Android.Net.Uri AsSyncAdapter(Android.Net.Uri? contentUri) => contentUri!.BuildUpon()!
        .AppendQueryParameter(CalendarContract.CallerIsSyncadapter, "true")!
        .AppendQueryParameter("account_name", AccountName)!
        .AppendQueryParameter("account_type", CalendarContract.AccountTypeLocal)!
        .Build()!;

    private static int Replace(IReadOnlyList<ScheduleEvent> events)
    {
        ContentResolver resolver = Platform.AppContext.ContentResolver!;
        long calendarId = FindOrCreateCalendar(resolver);
        MakeReadOnly(resolver, calendarId);

        resolver.Delete(AsSyncAdapter(CalendarContract.Events.ContentUri), "calendar_id = ?", [calendarId.ToString()]);

        Android.Net.Uri eventsUri = AsSyncAdapter(CalendarContract.Events.ContentUri);
        foreach (ScheduleEvent[] chunk in events.Chunk(BatchSize))
        {
            List<ContentProviderOperation> operations =
            [
                .. chunk.Select(item => ContentProviderOperation.NewInsert(eventsUri)
                    .WithValues(ToValues(calendarId, item))
                    .Build())
            ];
            resolver.ApplyBatch(CalendarContract.Authority, operations);
        }

        return events.Count;
    }

    private static long FindOrCreateCalendar(ContentResolver resolver)
    {
        using (ICursor? cursor = resolver.Query(
            CalendarContract.Calendars.ContentUri!,
            ["_id"],
            "account_name = ? AND account_type = ?",
            [AccountName, CalendarContract.AccountTypeLocal],
            null))
        {
            if (cursor is not null && cursor.MoveToFirst())
            {
                return cursor.GetLong(0);
            }
        }

        ContentValues values = new();
        values.Put("account_name", AccountName);
        values.Put("account_type", CalendarContract.AccountTypeLocal);
        values.Put("name", AccountName);
        values.Put("calendar_displayName", AccountName);
        values.Put("calendar_color", Android.Graphics.Color.ParseColor("#EA582E").ToArgb());
        values.Put("calendar_access_level", ReadOnlyAccessLevel);
        values.Put("ownerAccount", AccountName);
        values.Put("calendar_timezone", CalendarTimeZone);
        values.Put("sync_events", 1);
        values.Put("visible", 1);

        Android.Net.Uri? created = resolver.Insert(AsSyncAdapter(CalendarContract.Calendars.ContentUri), values);
        return ContentUris.ParseId(created!);
    }

    private static void MakeReadOnly(ContentResolver resolver, long calendarId)
    {
        ContentValues values = new();
        values.Put("calendar_access_level", ReadOnlyAccessLevel);
        resolver.Update(
            AsSyncAdapter(ContentUris.WithAppendedId(CalendarContract.Calendars.ContentUri!, calendarId)),
            values,
            null,
            null);
    }

    private static ContentValues ToValues(long calendarId, ScheduleEvent item)
    {
        ContentValues values = new();
        values.Put("calendar_id", calendarId);
        values.Put("title", item.Title);
        values.Put("dtstart", item.Start.ToUnixTimeMilliseconds());
        values.Put("dtend", item.End.ToUnixTimeMilliseconds());
        values.Put("eventTimezone", CalendarTimeZone);
        values.Put("eventLocation", item.Room);
        values.Put("description", string.Join("\n", new[] { item.Teacher, item.Format }.Where(part => part.Length > 0)));
        return values;
    }
}
