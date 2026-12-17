namespace CaptainsKompasSchedule.Services;

/// <summary>
/// Used on platforms that have no background scheduler implementation yet.
/// </summary>
public sealed class UnsupportedBackgroundSync : IBackgroundSync
{
    public void Schedule()
    {
    }

    public void Cancel()
    {
    }
}
