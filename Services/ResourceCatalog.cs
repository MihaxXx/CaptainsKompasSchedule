using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CaptainsKompasSchedule.Models;

namespace CaptainsKompasSchedule.Services;

/// <summary>
/// Builds the teacher and room schedules from the full schedule data and keeps them as a JSON file next to the
/// offline copy. The site has no teacher or room schedule of its own, so every lesson of every group is
/// expanded and regrouped here.
/// </summary>
public sealed class ResourceCatalog
{
    /// <summary>
    /// Changes whenever what an index holds changes, so an index saved by an older version is rebuilt.
    /// </summary>
    private const string IndexVersion = "2";

    private readonly string path = Path.Combine(FileSystem.AppDataDirectory, "resources.json");

    private ResourceIndex? cached;

    /// <summary>
    /// The saved index, or null when none was built.
    /// </summary>
    public async Task<ResourceIndex?> LoadAsync()
    {
        if (cached is not null || !File.Exists(path))
        {
            return cached;
        }

        try
        {
            await using FileStream stream = File.OpenRead(path);
            cached = await JsonSerializer.DeserializeAsync<ResourceIndex>(stream);
        }
        catch (JsonException)
        {
            cached = null;
        }

        return cached;
    }

    public async Task<ResourceIndex> RebuildAsync(ScheduleSnapshot snapshot)
    {
        ResourceIndex index = await Task.Run(() => Build(snapshot));
        string temporary = path + ".tmp";
        await using (FileStream stream = File.Create(temporary))
        {
            await JsonSerializer.SerializeAsync(stream, index);
        }

        File.Move(temporary, path, overwrite: true);
        cached = index;
        return index;
    }

    /// <summary>
    /// True when <paramref name="index"/> was built from exactly the data in <paramref name="snapshot"/>.
    /// </summary>
    public static bool IsCurrent(ResourceIndex index, ScheduleSnapshot snapshot) =>
        index.Fingerprint == Fingerprint(snapshot);

    public void Clear()
    {
        cached = null;
        File.Delete(path);
    }

    private static string Fingerprint(ScheduleSnapshot snapshot)
    {
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes(IndexVersion));
        hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(snapshot.Templates));
        hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(snapshot.Events));
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private static ResourceIndex Build(ScheduleSnapshot snapshot)
    {
        (DateOnly from, DateOnly to) = ScheduleExpander.CoveredRange(snapshot);
        Dictionary<string, IndexedLesson> merged = [];
        foreach (GroupChoice group in ScheduleExpander.Groups(snapshot, DateOnly.FromDateTime(DateTime.Today)))
        {
            foreach (ScheduleEvent entry in ScheduleExpander.Expand(snapshot, group, from, to))
            {
                string room = entry.Room == "онлайн" ? "" : entry.Room;
                if (entry.Kind is EventKind.Meeting or EventKind.Personal || entry.Visibility == "private"
                    || (entry.Teacher.Length == 0 && room.Length == 0))
                {
                    continue;
                }

                string key = $"{entry.Start:O}|{entry.End:O}|{entry.Title}|{room}|{entry.Teacher}";
                if (!merged.TryGetValue(key, out IndexedLesson? lesson))
                {
                    lesson = new IndexedLesson
                    {
                        Start = entry.Start,
                        End = entry.End,
                        Title = entry.Title,
                        Room = room,
                        Teachers = entry.Teacher.Length > 0 ? [.. entry.Teacher.Split(", ")] : [],
                        Kind = entry.Kind,
                        Format = entry.Format,
                        Extra = entry.Extra
                    };
                    merged[key] = lesson;
                }

                if (!lesson.Groups.Contains(group.Display))
                {
                    lesson.Groups.Add(group.Display);
                }
            }
        }

        return new ResourceIndex
        {
            Fingerprint = Fingerprint(snapshot),
            BuiltAt = DateTimeOffset.UtcNow,
            Lessons = [.. merged.Values]
        };
    }
}
