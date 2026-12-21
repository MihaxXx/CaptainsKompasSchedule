using System.Diagnostics;
using Android.App;
using Android.App.Job;
using CaptainsKompasSchedule.Services;
using Microsoft.Extensions.DependencyInjection;

namespace CaptainsKompasSchedule;

/// <summary>
/// The entry point the system calls for the periodic refresh. It may run in a freshly started process with no
/// screen, so it takes everything from the MAUI service provider.
/// </summary>
[Service(Permission = "android.permission.BIND_JOB_SERVICE", Exported = true)]
public class ScheduleSyncJobService : JobService
{
    public override bool OnStartJob(JobParameters? parameters)
    {
        _ = Task.Run(() => RunAsync(parameters));
        return true;
    }

    public override bool OnStopJob(JobParameters? parameters) => true;

    private async Task RunAsync(JobParameters? parameters)
    {
        bool retry = false;
        try
        {
            IServiceProvider services = IPlatformApplication.Current!.Services;
            ScheduleRefresher refresher = services.GetRequiredService<ScheduleRefresher>();
            await refresher.UpdateResourcesAsync(await refresher.RefreshAsync());
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            Debug.WriteLine(exception);
            retry = true;
        }
        catch (KompasApiException exception)
        {
            Debug.WriteLine(exception);
        }
        finally
        {
            JobFinished(parameters, retry);
        }
    }
}
