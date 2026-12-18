using System.Globalization;

namespace CaptainsKompasSchedule.Services;

/// <summary>
/// The user's calendar choices and the outcome of the last calendar write, kept so the settings screen can
/// show them without any dialog.
/// </summary>
public sealed class CalendarSettings
{
    private const string AutoKey = "kompas.calendar.auto";

    private const string SuggestionKey = "kompas.calendar.suggestion";

    private const string WrittenAtKey = "kompas.calendar.writtenAt";

    private const string WrittenCountKey = "kompas.calendar.count";

    private const string ErrorKey = "kompas.calendar.error";

    /// <summary>
    /// Whether the app keeps the device calendar up to date on its own.
    /// </summary>
    public bool IsAutoEnabled
    {
        get => Preferences.Default.Get(AutoKey, false);
        set => Preferences.Default.Set(AutoKey, value);
    }

    /// <summary>
    /// True once the user answered the first-launch suggestion to turn calendar sync on.
    /// </summary>
    public bool SuggestionHandled
    {
        get => Preferences.Default.Get(SuggestionKey, false);
        set => Preferences.Default.Set(SuggestionKey, value);
    }

    public DateTimeOffset? LastWrittenAt =>
        DateTimeOffset.TryParse(
            Preferences.Default.Get(WrittenAtKey, ""), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTimeOffset value)
            ? value
            : null;

    public int LastWrittenCount => Preferences.Default.Get(WrittenCountKey, 0);

    /// <summary>
    /// A short explanation of why the last write failed, or empty when it did not.
    /// </summary>
    public string LastError => Preferences.Default.Get(ErrorKey, "");

    public void RecordWritten(int count)
    {
        Preferences.Default.Set(WrittenAtKey, DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        Preferences.Default.Set(WrittenCountKey, count);
        Preferences.Default.Remove(ErrorKey);
    }

    public void RecordFailure(string message) => Preferences.Default.Set(ErrorKey, message);

    /// <summary>
    /// Forgets that anything was written and turns automatic updates off, keeping the first-launch answer.
    /// </summary>
    public void RecordRemoved()
    {
        foreach (string key in new[] { AutoKey, WrittenAtKey, WrittenCountKey, ErrorKey })
        {
            Preferences.Default.Remove(key);
        }
    }

    /// <summary>
    /// Forgets everything, as when the user signs out.
    /// </summary>
    public void Reset()
    {
        foreach (string key in new[] { AutoKey, SuggestionKey, WrittenAtKey, WrittenCountKey, ErrorKey })
        {
            Preferences.Default.Remove(key);
        }
    }
}
