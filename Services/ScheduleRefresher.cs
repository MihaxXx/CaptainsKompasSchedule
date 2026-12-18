using System.Diagnostics;
using CaptainsKompasSchedule.Models;

namespace CaptainsKompasSchedule.Services;

/// <summary>
/// Refreshes the schedule from the site and, when the user enabled it, brings the device calendar in line with
/// the result. The page, the settings screen and the background job all go through here so they behave the same.
/// </summary>
public sealed class ScheduleRefresher(
    ScheduleSyncService sync, ICalendarSync calendar, CalendarSettings settings, GroupSelection selection)
{
    /// <summary>
    /// How far ahead entries are written to the calendar when nothing in the data reaches further.
    /// </summary>
    public const int CalendarDays = 180;

    /// <summary>
    /// The furthest back or ahead of today that entries are written, so one stray date in the data cannot
    /// flood the calendar.
    /// </summary>
    public const int MaxYears = 2;

    /// <summary>
    /// Every entry of the group the data covers, from the earliest start of a template or event to the latest
    /// end of validity, with at least <see cref="CalendarDays"/> ahead of today.
    /// </summary>
    public static IReadOnlyList<ScheduleEvent> All(ScheduleSnapshot snapshot, GroupChoice group)
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        List<DateOnly> starts = [.. snapshot.Templates.Select(t => ParseDate(t.ValidFrom)).OfType<DateOnly>()];
        starts.AddRange(snapshot.Events.Select(e => ParseDate(e.StartIso)).OfType<DateOnly>());
        List<DateOnly> ends = [.. snapshot.Templates.Select(t => ParseDate(t.ValidUntil)).OfType<DateOnly>()];
        ends.AddRange(starts);

        DateOnly from = starts.Count > 0 ? DateOnly.FromDayNumber(Math.Min(today.DayNumber, starts.Min().DayNumber)) : today;
        DateOnly to = DateOnly.FromDayNumber(Math.Max(today.AddDays(CalendarDays).DayNumber, ends.Count > 0 ? ends.Max().DayNumber + 1 : 0));
        DateOnly earliest = today.AddYears(-MaxYears);
        DateOnly latest = today.AddYears(MaxYears);
        return ScheduleExpander.Expand(snapshot, group, from < earliest ? earliest : from, to > latest ? latest : to);
    }

    private static DateOnly? ParseDate(string? iso) =>
        iso is { Length: >= 10 } && DateOnly.TryParseExact(iso[..10], "yyyy-MM-dd", out DateOnly date) ? date : null;

    public async Task<ScheduleSnapshot> RefreshAsync()
    {
        ScheduleSnapshot snapshot = await sync.SyncAsync();
        await MirrorToCalendarAsync(snapshot);
        return snapshot;
    }

    /// <summary>
    /// Writes all entries of the selected group to the calendar and records the outcome. The caller is
    /// responsible for having the calendar permission. Returns the number of entries written, or 0 when the
    /// snapshot has no group to write.
    /// </summary>
    public async Task<int> WriteToCalendarAsync(ScheduleSnapshot snapshot)
    {
        GroupChoice? group = selection.Resolve(snapshot);
        if (group is null)
        {
            return 0;
        }

        int written = await calendar.ReplaceEventsAsync(All(snapshot, group));
        settings.RecordWritten(written);
        return written;
    }

    /// <summary>
    /// Updates the calendar after a refresh when automatic updates are on and the permission is already
    /// granted. It never asks for permission and never fails the caller: a calendar problem must not undo a
    /// successful refresh, so it is recorded for the settings screen instead.
    /// </summary>
    public async Task MirrorToCalendarAsync(ScheduleSnapshot snapshot)
    {
        if (!settings.IsAutoEnabled || !calendar.IsSupported)
        {
            return;
        }

        try
        {
            if (await CalendarPermission.IsGrantedAsync())
            {
                await WriteToCalendarAsync(snapshot);
            }
            else
            {
                settings.RecordFailure("Нет доступа к календарю");
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Debug.WriteLine(exception);
            settings.RecordFailure("Не удалось обновить календарь");
        }
    }
}
