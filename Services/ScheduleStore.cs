using System.Text.Json;
using CaptainsKompasSchedule.Models;

namespace CaptainsKompasSchedule.Services;

/// <summary>
/// Persists the synced schedule as a JSON file so it stays available offline.
/// </summary>
public sealed class ScheduleStore
{
    private readonly string path = Path.Combine(FileSystem.AppDataDirectory, "schedule.json");

    public async Task<ScheduleSnapshot> LoadAsync()
    {
        if (!File.Exists(path))
        {
            return new ScheduleSnapshot();
        }

        try
        {
            await using FileStream stream = File.OpenRead(path);
            return await JsonSerializer.DeserializeAsync<ScheduleSnapshot>(stream) ?? new ScheduleSnapshot();
        }
        catch (JsonException)
        {
            return new ScheduleSnapshot();
        }
    }

    public async Task SaveAsync(ScheduleSnapshot snapshot)
    {
        string temporary = path + ".tmp";
        await using (FileStream stream = File.Create(temporary))
        {
            await JsonSerializer.SerializeAsync(stream, snapshot);
        }

        File.Move(temporary, path, overwrite: true);
    }

    public void Clear()
    {
        File.Delete(path);
    }
}
