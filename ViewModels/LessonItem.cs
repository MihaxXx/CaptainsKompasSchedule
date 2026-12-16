using CaptainsKompasSchedule.Models;

namespace CaptainsKompasSchedule.ViewModels;

public sealed class LessonItem(ScheduleEvent source)
{
    public ScheduleEvent Source { get; } = source;

    public KindStyle Style { get; } = KindStyle.For(source.Kind);

    public Color Background => Application.Current?.RequestedTheme == AppTheme.Dark
        ? Style.DarkBackground
        : Style.LightBackground;

    public string Title => Source.Title;

    public string Start => Source.Start.ToString("HH:mm");

    public string End => Source.End.ToString("HH:mm");

    public string Teacher => Source.Teacher;

    public bool HasTeacher => Source.Teacher.Length > 0;

    public string Room => Source.Room;

    public bool HasRoom => Source.Room.Length > 0;
}
