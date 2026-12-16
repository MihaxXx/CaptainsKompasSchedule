using System.Globalization;
using CaptainsKompasSchedule.Models;
using CaptainsKompasSchedule.Services;

namespace CaptainsKompasSchedule;

public partial class MainPage : ContentPage
{
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

    private readonly ScheduleStore _store = new();

    private ScheduleSnapshot _snapshot = new();

    private DateOnly _weekStart = StartOfWeek(DateOnly.FromDateTime(DateTime.Today));

    public MainPage()
    {
        InitializeComponent();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _ = this.RunSafelyAsync(ReloadAsync);
    }

    private static DateOnly StartOfWeek(DateOnly date) =>
        date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    private async Task ReloadAsync()
    {
        _snapshot = await _store.LoadAsync();
        Render();
    }

    private void Render()
    {
        DateTimeOffset from = new(_weekStart.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(3));
        DateTimeOffset to = from.AddDays(7);

        DaysView.ItemsSource = _snapshot.Events
            .Where(e => e.Start >= from && e.Start < to)
            .GroupBy(e => DateOnly.FromDateTime(e.Start.DateTime))
            .OrderBy(g => g.Key)
            .Select(g => new DayGroup(g.Key, g.OrderBy(e => e.Start)))
            .ToList();

        WeekLabel.Text = $"{_weekStart.ToString("d MMM", Russian)} — {_weekStart.AddDays(6).ToString("d MMM", Russian)}";
        StatusLabel.Text = _snapshot.LastSyncedAt is { } synced
            ? $"Сохранено офлайн · обновлено {synced.ToLocalTime():dd.MM HH:mm}"
            : "Данных пока нет";
    }

    private void OnPreviousWeekClicked(object? sender, EventArgs e)
    {
        _weekStart = _weekStart.AddDays(-7);
        Render();
    }

    private void OnNextWeekClicked(object? sender, EventArgs e)
    {
        _weekStart = _weekStart.AddDays(7);
        Render();
    }

    private void OnSyncClicked(object? sender, EventArgs e)
    {
        _ = this.RunSafelyAsync(() => Navigation.PushAsync(new SyncPage(_store)));
    }

    private void OnExportClicked(object? sender, EventArgs e)
    {
        _ = this.RunSafelyAsync(ExportAsync);
    }

    private async Task ExportAsync()
    {
        DateTimeOffset from = DateTimeOffset.Now.AddDays(-1);
        List<ScheduleEvent> upcoming = [.. _snapshot.Events.Where(ev => ev.End >= from)];
        if (upcoming.Count == 0)
        {
            await DisplayAlertAsync("Экспорт", "Нет сохранённых занятий для экспорта", "OK");
            return;
        }

        string path = Path.Combine(FileSystem.CacheDirectory, "kompas-schedule.ics");
        await File.WriteAllTextAsync(path, IcsExporter.Build(upcoming));
        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = "Расписание в календарь",
            File = new ShareFile(path, "text/calendar")
        });
    }
}
