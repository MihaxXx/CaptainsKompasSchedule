using System.ComponentModel;
using CaptainsKompasSchedule.Models;

namespace CaptainsKompasSchedule.ViewModels;

public sealed class LessonItem(ScheduleEvent source, bool tint) : INotifyPropertyChanged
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

    public string Teacher => Source.Teacher;

    public bool HasTeacher => Source.Teacher.Length > 0;

    public string Room => Source.Room;

    public bool HasRoom => Source.Room.Length > 0;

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
