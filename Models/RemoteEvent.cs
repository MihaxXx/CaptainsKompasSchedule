using System.Text.Json.Serialization;

namespace CaptainsKompasSchedule.Models;

/// <summary>
/// A one-off calendar event stored by the site, with absolute ISO 8601 start and end times.
/// </summary>
public sealed class RemoteEvent
{
    public string Id { get; set; } = "";

    public string Title { get; set; } = "";

    [JsonPropertyName("startISO")]
    public string StartIso { get; set; } = "";

    [JsonPropertyName("endISO")]
    public string EndIso { get; set; } = "";

    public string Kind { get; set; } = "";

    public string? Course { get; set; }

    public string? Location { get; set; }

    public string? InviteStatus { get; set; }

    public string? OwnerName { get; set; }

    public string? WithStudent { get; set; }

    public string? WithMentor { get; set; }

    /// <summary>
    /// "course", "private" or anything else for everyone.
    /// </summary>
    public string? Visibility { get; set; }

    public string? Note { get; set; }
}
