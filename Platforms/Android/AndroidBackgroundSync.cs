using Android.App.Job;
using Android.Content;
using CaptainsKompasSchedule.Services;

namespace CaptainsKompasSchedule;

/// <summary>
/// Schedules a periodic system job that refreshes the schedule and the calendar while the app is closed. The
/// system decides the exact moment, runs it only with a network connection, and restores it after a reboot.
/// </summary>
public sealed class AndroidBackgroundSync : IBackgroundSync
{
    internal const int JobId = 7101;

    private static readonly long _intervalMilliseconds = (long)TimeSpan.FromHours(6).TotalMilliseconds;

    public void Schedule()
    {
        JobScheduler scheduler = GetScheduler();
        if (OperatingSystem.IsAndroidVersionAtLeast(24) && scheduler.GetPendingJob(JobId) is not null)
        {
            return;
        }

        ComponentName component = new(Platform.AppContext, Java.Lang.Class.FromType(typeof(ScheduleSyncJobService)));
        JobInfo job = new JobInfo.Builder(JobId, component)
            .SetRequiredNetworkType(NetworkType.Any)!
            .SetPeriodic(_intervalMilliseconds)!
            .SetPersisted(true)!
            .Build()!;
        scheduler.Schedule(job);
    }

    public void Cancel()
    {
        GetScheduler().Cancel(JobId);
    }

    private static JobScheduler GetScheduler() =>
        (JobScheduler)Platform.AppContext.GetSystemService(Context.JobSchedulerService)!;
}
