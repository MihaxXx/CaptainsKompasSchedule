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
    /// How far ahead entries are written to the calendar.
    /// </summary>
    public const int CalendarDays = 180;

    public static IReadOnlyList<ScheduleEvent> Upcoming(ScheduleSnapshot snapshot, GroupChoice group)
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        return ScheduleExpander.Expand(snapshot, group, today, today.AddDays(CalendarDays));
    }

    public async Task<ScheduleSnapshot> RefreshAsync()
    {
        ScheduleSnapshot snapshot = await sync.SyncAsync();
        await MirrorToCalendarAsync(snapshot);
        return snapshot;
    }

    /// <summary>
    /// Writes the upcoming entries of the selected group to the calendar and records the outcome. The caller is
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

        int written = await calendar.ReplaceEventsAsync(Upcoming(snapshot, group));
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
