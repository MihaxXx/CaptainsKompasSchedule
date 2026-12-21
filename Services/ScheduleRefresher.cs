using System.Diagnostics;
using CaptainsKompasSchedule.Models;

namespace CaptainsKompasSchedule.Services;

/// <summary>
/// Refreshes the schedule from the site and, when the user enabled it, brings the device calendar in line with
/// the result. The page, the settings screen and the background job all go through here so they behave the same.
/// </summary>
public sealed class ScheduleRefresher(
    ScheduleSyncService sync,
    ICalendarSync calendar,
    AppSettings settings,
    GroupSelection selection,
    ResourceCatalog catalog)
{
    /// <summary>
    /// Every entry of the group the data covers, see <see cref="ScheduleExpander.CoveredRange"/>.
    /// </summary>
    public static IReadOnlyList<ScheduleEvent> All(ScheduleSnapshot snapshot, GroupChoice group)
    {
        (DateOnly from, DateOnly to) = ScheduleExpander.CoveredRange(snapshot);
        return ScheduleExpander.Expand(snapshot, group, from, to);
    }

    public async Task<ScheduleSnapshot> RefreshAsync()
    {
        ScheduleSnapshot snapshot = await sync.SyncAsync();
        await MirrorToCalendarAsync(snapshot);
        return snapshot;
    }

    public bool ResourcesEnabled => settings.ResourcesEnabled;

    /// <summary>
    /// Refreshes the schedule and rebuilds the teacher and room schedules from it whether or not it changed.
    /// </summary>
    public async Task<ScheduleSnapshot> RefreshAllAsync()
    {
        ScheduleSnapshot snapshot = await RefreshAsync();
        await catalog.RebuildAsync(snapshot);
        return snapshot;
    }

    /// <summary>
    /// Rebuilds the teacher and room schedules when they are enabled and the data they were built from has
    /// changed since.
    /// </summary>
    public async Task UpdateResourcesAsync(ScheduleSnapshot snapshot)
    {
        if (!settings.ResourcesEnabled)
        {
            return;
        }

        ResourceIndex? index = await catalog.LoadAsync();
        if (index is null || !ResourceCatalog.IsCurrent(index, snapshot))
        {
            await catalog.RebuildAsync(snapshot);
        }
    }

    /// <summary>
    /// Turns the teacher and room schedules on after building them from <paramref name="snapshot"/>.
    /// </summary>
    public async Task EnableResourcesAsync(ScheduleSnapshot snapshot)
    {
        await catalog.RebuildAsync(snapshot);
        settings.ResourcesEnabled = true;
    }

    public void ClearResources()
    {
        settings.ResourcesEnabled = false;
        catalog.Clear();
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
