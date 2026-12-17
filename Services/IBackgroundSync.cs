namespace CaptainsKompasSchedule.Services;

/// <summary>
/// Runs <see cref="ScheduleRefresher"/> periodically while the app is not open. Each platform supplies its own
/// scheduler.
/// </summary>
public interface IBackgroundSync
{
    /// <summary>
    /// Makes sure the periodic refresh is scheduled; does nothing when it already is.
    /// </summary>
    void Schedule();

    void Cancel();
}
