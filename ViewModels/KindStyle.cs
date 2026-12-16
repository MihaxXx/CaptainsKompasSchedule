using CaptainsKompasSchedule.Models;

namespace CaptainsKompasSchedule.ViewModels;

/// <summary>
/// Label and colours of an <see cref="EventKind"/>. Lesson, online, karate, module and event colours are the
/// ones read from the site's own schedule; meeting and personal are not shown there for a student and use
/// brand colours.
/// </summary>
public sealed record KindStyle(EventKind Kind, string Label, Color Accent)
{
    private static readonly Color _darkCard = Color.FromArgb("#172831");

    public static IReadOnlyList<KindStyle> All { get; } =
    [
        new(EventKind.Lesson, "Занятие", Color.FromArgb("#159E93")),
        new(EventKind.Online, "Онлайн", Color.FromArgb("#4F93D0")),
        new(EventKind.Karate, "Карате", Color.FromArgb("#E66B53")),
        new(EventKind.Module, "Модуль", Color.FromArgb("#617AD6")),
        new(EventKind.Event, "Событие", Color.FromArgb("#9670C9")),
        new(EventKind.Meeting, "Встреча", Color.FromArgb("#EA582E")),
        new(EventKind.Personal, "Личное", Color.FromArgb("#E8A317"))
    ];

    public Color LightBackground => Mix(Colors.White, 0.07f);

    public Color DarkBackground => Mix(_darkCard, 0.16f);

    public Color ChipBackground => Accent.WithAlpha(0.22f);

    public static KindStyle For(EventKind kind) => All.First(style => style.Kind == kind);

    private Color Mix(Color background, float accentShare) => Color.FromRgb(
        (Accent.Red * accentShare) + (background.Red * (1 - accentShare)),
        (Accent.Green * accentShare) + (background.Green * (1 - accentShare)),
        (Accent.Blue * accentShare) + (background.Blue * (1 - accentShare)));
}
