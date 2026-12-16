using System.Globalization;

namespace CaptainsKompasSchedule.Models;

public sealed class DayGroup : List<ScheduleEvent>
{
    public DayGroup(DateOnly date, IEnumerable<ScheduleEvent> events) : base(events)
    {
        Date = date;
    }

    public DateOnly Date { get; }

    public string Title => Date.ToString("dddd, d MMMM", CultureInfo.GetCultureInfo("ru-RU"));
}
