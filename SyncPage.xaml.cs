using CaptainsKompasSchedule.Services;

namespace CaptainsKompasSchedule;

/// <summary>
/// Hosts the real site so the user signs in on the site's own form; the app never sees the credentials.
/// Saving reads the rendered week out of the page and stores it for offline use.
/// </summary>
public partial class SyncPage : ContentPage
{
    private readonly ScheduleStore _store;

    public SyncPage(ScheduleStore store)
    {
        _store = store;
        InitializeComponent();
        Site.Source = SiteScraper.ScheduleUrl;
    }

    private void OnNavigated(object? sender, WebNavigatedEventArgs e)
    {
        if (e.Result != WebNavigationResult.Success)
        {
            HintLabel.Text = "Нет соединения с сайтом. Офлайн доступны ранее сохранённые недели.";
        }
    }

    private void OnSaveClicked(object? sender, EventArgs e)
    {
        _ = this.RunSafelyAsync(SaveAsync);
    }

    private async Task SaveAsync()
    {
        SaveButton.IsEnabled = false;
        try
        {
            string? raw = await Site.EvaluateJavaScriptAsync(SiteScraper.ExtractScript);
            SiteScraper.WeekResult? week = SiteScraper.Parse(raw);
            if (week is null || week.Events.Count == 0)
            {
                HintLabel.Text = "Расписание на странице не найдено. Войдите и откройте раздел «Расписание».";
                return;
            }

            await _store.SaveWeekAsync(week.Group, week.WeekStart, week.Events);
            HintLabel.Text = $"Сохранено занятий: {week.Events.Count}. Можно перейти на другую неделю или вернуться назад.";
        }
        finally
        {
            SaveButton.IsEnabled = true;
        }
    }
}
