using System.Text.Json;
using CaptainsKompasSchedule.Models;

namespace CaptainsKompasSchedule.Services;

/// <summary>
/// Downloads the schedule collections and replaces the offline copy. The stored data is left untouched when
/// any request fails.
/// </summary>
public sealed class ScheduleSyncService(KompasApi api, ScheduleStore store)
{
    private static readonly JsonSerializerOptions _options = new(JsonSerializerDefaults.Web);

    public async Task<ScheduleSnapshot> SyncAsync()
    {
        IReadOnlyDictionary<string, IReadOnlyList<JsonElement>> bundle =
            await api.FetchCollectionsAsync("scheduleTemplates", "scheduleEvents");

        ScheduleSnapshot snapshot = new()
        {
            LastSyncedAt = DateTimeOffset.UtcNow,
            Templates = [.. Read<ScheduleTemplate>(bundle["scheduleTemplates"])],
            Events = [.. Read<RemoteEvent>(bundle["scheduleEvents"])]
        };
        await store.SaveAsync(snapshot);
        return snapshot;
    }

    private static IEnumerable<T> Read<T>(IEnumerable<JsonElement> rows)
        where T : class
    {
        foreach (JsonElement row in rows)
        {
            T? item = null;
            try
            {
                item = row.Deserialize<T>(_options);
            }
            catch (JsonException)
            {
            }

            if (item is not null)
            {
                yield return item;
            }
        }
    }
}
