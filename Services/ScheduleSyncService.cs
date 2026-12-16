using System.Text.Json;
using CaptainsKompasSchedule.Models;

namespace CaptainsKompasSchedule.Services;

/// <summary>
/// Downloads the schedule collections of the signed-in account and replaces the offline copy. The stored data
/// is left untouched when any request fails.
/// </summary>
public sealed class ScheduleSyncService(KompasApi api, ScheduleStore store)
{
    private static readonly JsonSerializerOptions _options = new(JsonSerializerDefaults.Web);

    public async Task<ScheduleSnapshot> SyncAsync()
    {
        IReadOnlyDictionary<string, IReadOnlyList<JsonElement>> bundle =
            await api.FetchCollectionsAsync("scheduleTemplates", "scheduleEvents", "rosterStudents");

        ScheduleSnapshot snapshot = new()
        {
            LastSyncedAt = DateTimeOffset.UtcNow,
            Templates = [.. Read<ScheduleTemplate>(bundle["scheduleTemplates"])],
            Events = [.. Read<RemoteEvent>(bundle["scheduleEvents"])],
            Profile = await ResolveProfileAsync(bundle["rosterStudents"])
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

    private static bool IsRow(JsonElement row, string id) =>
        row.ValueKind == JsonValueKind.Object
        && row.TryGetProperty("id", out JsonElement value)
        && value.ValueKind == JsonValueKind.String
        && value.GetString() == id;

    /// <summary>
    /// Finds the signed-in student's own roster row. Failing to do so only means no group is preselected, so
    /// every problem except an expired session is swallowed. No other student's row is kept.
    /// </summary>
    private async Task<StudentProfile?> ResolveProfileAsync(IReadOnlyList<JsonElement> roster)
    {
        try
        {
            JsonElement me = await api.FetchMeAsync();
            foreach (string property in new[] { "personId", "profileCardId" })
            {
                if (me.ValueKind == JsonValueKind.Object
                    && me.TryGetProperty(property, out JsonElement id)
                    && id.ValueKind == JsonValueKind.String
                    && roster.FirstOrDefault(row => IsRow(row, id.GetString()!)) is { ValueKind: JsonValueKind.Object } own)
                {
                    return StudentProfile.From(own);
                }
            }

            return null;
        }
        catch (Exception exception) when (exception is KompasApiException and not AuthRequiredException
            or HttpRequestException)
        {
            return null;
        }
    }
}
