using System.Text.Json;
using CaptainsKompasSchedule.Models;

namespace CaptainsKompasSchedule.Services;

/// <summary>
/// Persists the synced schedule as a JSON file so it stays available offline.
/// </summary>
public sealed class ScheduleStore
{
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

    public async Task SaveAsync(ScheduleSnapshot snapshot)
    {
        string temporary = _path + ".tmp";
        await using (FileStream stream = File.Create(temporary))
        {
            await JsonSerializer.SerializeAsync(stream, snapshot);
        }

        File.Move(temporary, _path, overwrite: true);
    }

    public void Clear()
    {
        File.Delete(_path);
    }
}
