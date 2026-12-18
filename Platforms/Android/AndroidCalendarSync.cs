using Android.Content;
using Android.Database;
using Android.Provider;
using CaptainsKompasSchedule.Models;
using CaptainsKompasSchedule.Services;

namespace CaptainsKompasSchedule;

/// <summary>
/// Keeps the schedule in a calendar of its own on the device, under a <see cref="CalendarAccount"/> named after
/// the signed-in site user. It is never mixed with the user's other calendars and is not uploaded anywhere. The
/// calendar is read-only for calendar apps, because every sync replaces its contents and an edit would be
/// lost; the app itself writes through the sync-adapter route, which ignores the access level.
/// </summary>
public sealed class AndroidCalendarSync(SupabaseAuth auth) : ICalendarSync
{
    private const string CalendarTimeZone = "Europe/Moscow";

    private const int ReadOnlyAccessLevel = 200;

    private const int BatchSize = 100;

    public bool IsSupported => true;

    public async Task<int> ReplaceEventsAsync(IReadOnlyList<ScheduleEvent> events)
    {
        string account = await auth.GetEmailAsync() ?? CalendarAccount.FallbackName;
        return await Task.Run(() => Replace(account, events));
    }

    public Task RemoveAsync() => Task.Run(CalendarAccount.RemoveAll);

    private static Android.Net.Uri AsSyncAdapter(Android.Net.Uri? contentUri, string account) => contentUri!.BuildUpon()!
        .AppendQueryParameter(CalendarContract.CallerIsSyncadapter, "true")!
        .AppendQueryParameter("account_name", account)!
        .AppendQueryParameter("account_type", CalendarAccount.Type)!
        .Build()!;

    private static int Replace(string account, IReadOnlyList<ScheduleEvent> events)
    {
        CalendarAccount.Ensure(account);
        ContentResolver resolver = Platform.AppContext.ContentResolver!;
        long calendarId = FindOrCreateCalendar(resolver, account);
        MakeReadOnly(resolver, calendarId, account);

        resolver.Delete(AsSyncAdapter(CalendarContract.Events.ContentUri, account), "calendar_id = ?", [calendarId.ToString()]);

        Android.Net.Uri eventsUri = AsSyncAdapter(CalendarContract.Events.ContentUri, account);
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

    private static long FindOrCreateCalendar(ContentResolver resolver, string account)
    {
        using (ICursor? cursor = resolver.Query(
            CalendarContract.Calendars.ContentUri!,
            ["_id"],
            "account_name = ? AND account_type = ?",
            [account, CalendarAccount.Type],
            null))
        {
            if (cursor is not null && cursor.MoveToFirst())
            {
                return cursor.GetLong(0);
            }
        }

        ContentValues values = new();
        values.Put("account_name", account);
        values.Put("account_type", CalendarAccount.Type);
        values.Put("name", CalendarAccount.CalendarName);
        values.Put("calendar_displayName", CalendarAccount.CalendarName);
        values.Put("calendar_color", Android.Graphics.Color.ParseColor("#EA582E").ToArgb());
        values.Put("calendar_access_level", ReadOnlyAccessLevel);
        values.Put("ownerAccount", account);
        values.Put("calendar_timezone", CalendarTimeZone);
        values.Put("sync_events", 1);
        values.Put("visible", 1);

        Android.Net.Uri? created = resolver.Insert(AsSyncAdapter(CalendarContract.Calendars.ContentUri, account), values);
        return ContentUris.ParseId(created!);
    }

    private static void MakeReadOnly(ContentResolver resolver, long calendarId, string account)
    {
        ContentValues values = new();
        values.Put("calendar_access_level", ReadOnlyAccessLevel);
        resolver.Update(
            AsSyncAdapter(ContentUris.WithAppendedId(CalendarContract.Calendars.ContentUri!, calendarId), account),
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
