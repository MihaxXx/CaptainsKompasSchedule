using CaptainsKompasSchedule.Models;

namespace CaptainsKompasSchedule.Services;

/// <summary>
/// Decides which course and group the schedule is shown for, and remembers the user's choice. It lives outside
/// the page so that background work resolves the same group the screen shows.
/// </summary>
public sealed class GroupSelection
{
    private const string PreferenceKey = "kompas.group";

    public IReadOnlyList<GroupChoice> Available(ScheduleSnapshot snapshot) =>
        ScheduleExpander.Groups(snapshot, DateOnly.FromDateTime(DateTime.Today));

    /// <summary>
    /// The group the user chose last time, else the student's own group from the site, else the first one
    /// available, else null when the snapshot holds no groups.
    /// </summary>
    public GroupChoice? Resolve(ScheduleSnapshot snapshot)
    {
        IReadOnlyList<GroupChoice> groups = Available(snapshot);
        string saved = Preferences.Default.Get(PreferenceKey, "");
        return groups.FirstOrDefault(g => g.Key == saved)
            ?? groups.FirstOrDefault(g => g == snapshot.Profile?.Choice)
            ?? groups.FirstOrDefault();
    }

    public void Save(GroupChoice choice) => Preferences.Default.Set(PreferenceKey, choice.Key);

    public void Clear() => Preferences.Default.Remove(PreferenceKey);
}
