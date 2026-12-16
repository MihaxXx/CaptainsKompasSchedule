using System.Text.Json;
using CaptainsKompasSchedule.Models;

namespace CaptainsKompasSchedule.Services;

/// <summary>
/// Persists the schedule as a JSON file so it stays available offline.
/// </summary>
public sealed class ScheduleStore
{
    private static readonly TimeSpan MoscowOffset = TimeSpan.FromHours(3);

    private readonly string _path = Path.Combine(FileSystem.AppDataDirectory, "schedule.json");

    public async Task<ScheduleSnapshot> LoadAsync()
    {
        if (!File.Exists(_path))
        {
            return new ScheduleSnapshot();
        }

        try
        {
            await using FileStream stream = File.OpenRead(_path);
            return await JsonSerializer.DeserializeAsync<ScheduleSnapshot>(stream) ?? new ScheduleSnapshot();
        }
        catch (JsonException)
        {
            return new ScheduleSnapshot();
        }
    }

    /// <summary>
    /// Replaces the stored events of <paramref name="group"/> that fall into the Monday-based week starting
    /// at <paramref name="weekStart"/> with <paramref name="events"/>, and stamps the sync time.
    /// </summary>
    public async Task SaveWeekAsync(string group, DateOnly weekStart, IReadOnlyList<ScheduleEvent> events)
    {
        ScheduleSnapshot snapshot = await LoadAsync();
        DateTimeOffset from = new(weekStart.ToDateTime(TimeOnly.MinValue), MoscowOffset);
        DateTimeOffset to = from.AddDays(7);

        snapshot.Events.RemoveAll(e => e.Group == group && e.Start >= from && e.Start < to);
        snapshot.Events.AddRange(events);
        snapshot.LastSyncedAt = DateTimeOffset.UtcNow;

        await using FileStream stream = File.Create(_path);
        await JsonSerializer.SerializeAsync(stream, snapshot);
    }
}
