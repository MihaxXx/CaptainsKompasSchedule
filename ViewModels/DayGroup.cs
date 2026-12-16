using System.Globalization;

namespace CaptainsKompasSchedule.ViewModels;

public sealed class DayGroup(DateOnly date, IEnumerable<LessonItem> lessons) : List<LessonItem>(lessons)
{
    private static readonly CultureInfo _russian = CultureInfo.GetCultureInfo("ru-RU");

    public bool IsToday { get; } = date == DateOnly.FromDateTime(DateTime.Today);

    public string Title
    {
        get
        {
            string text = date.ToString("dddd, d MMMM", _russian);
            return char.ToUpper(text[0], _russian) + text[1..];
        }
    }
}
