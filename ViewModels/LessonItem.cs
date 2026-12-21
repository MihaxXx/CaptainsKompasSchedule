using System.ComponentModel;
using CaptainsKompasSchedule.Models;

namespace CaptainsKompasSchedule.ViewModels;

public sealed class LessonItem(ScheduleEvent source, bool tint, string? subtitle = null, bool showRoom = true) : INotifyPropertyChanged
{
    private bool isNow;

    public event PropertyChangedEventHandler? PropertyChanged;

    public ScheduleEvent Source { get; } = source;

    public KindStyle Style { get; } = KindStyle.For(source.Kind);

    public Color Background => Application.Current?.RequestedTheme == AppTheme.Dark
        ? tint ? Style.DarkBackground : (Color)Application.Current.Resources["CardDark"]
        : tint ? Style.LightBackground : (Color)Application.Current!.Resources["CardLight"];

    public string Title => Source.Title;

    public string Start => Source.Start.ToString("HH:mm");

    public string End => Source.End.ToString("HH:mm");

    /// <summary>
    /// The line under the title: the teacher unless the page shows something else there.
    /// </summary>
    public string Subtitle => subtitle ?? Source.Teacher;

    public bool HasSubtitle => Subtitle.Length > 0;

    public string Room => showRoom ? Source.Room : "";

    public bool HasRoom => Room.Length > 0;

    /// <summary>
    /// True while the lesson is going on.
    /// </summary>
    public bool IsNow
    {
        get => isNow;
        private set
        {
            if (isNow == value)
            {
                return;
            }

            isNow = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsNow)));
        }
    }

    public void UpdateNow(DateTimeOffset now)
    {
        IsNow = Source.Start <= now && now < Source.End;
    }
}
