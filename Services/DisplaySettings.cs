namespace CaptainsKompasSchedule.Services;

/// <summary>
/// How the schedule looks, as chosen on the settings screen.
/// </summary>
public sealed class DisplaySettings
{
    private const string TintKey = "kompas.display.tint";

    /// <summary>
    /// Whether lesson cards are tinted with the colour of their kind; when false they use the plain card colour.
    /// </summary>
    public bool TintCards
    {
        get => Preferences.Default.Get(TintKey, true);
        set => Preferences.Default.Set(TintKey, value);
    }
}
