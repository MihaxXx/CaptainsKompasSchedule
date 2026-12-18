using System.Diagnostics;
using System.Globalization;
using CaptainsKompasSchedule.Models;
using CaptainsKompasSchedule.Services;
using CaptainsKompasSchedule.ViewModels;

namespace CaptainsKompasSchedule;

public partial class MainPage : ContentPage
{
    private static readonly TimeSpan _staleAfter = TimeSpan.FromMinutes(15);

    private static readonly TimeSpan _nowInterval = TimeSpan.FromSeconds(30);

    private static readonly CultureInfo _russian = CultureInfo.GetCultureInfo("ru-RU");

    private readonly SupabaseAuth auth;

    private readonly ScheduleStore store;

    private readonly ScheduleRefresher refresher;

    private readonly GroupSelection selection;

    private readonly CalendarSettings calendarSettings;

    private readonly ICalendarSync calendar;

    private readonly IBackgroundSync background;

    private readonly DisplaySettings display;

    private readonly IServiceProvider services;

    private ScheduleSnapshot snapshot = new();

    private IReadOnlyList<GroupChoice> groups = [];

    private GroupChoice? selected;

    private List<LessonItem> items = [];

    private IDispatcherTimer? nowTimer;

    private DateOnly weekStart = StartOfWeek(DateOnly.FromDateTime(DateTime.Today));

    private string offlineNote = "";

    private bool isSyncing;

    public MainPage(
        SupabaseAuth auth,
        ScheduleStore store,
        ScheduleRefresher refresher,
        GroupSelection selection,
        CalendarSettings calendarSettings,
        ICalendarSync calendar,
        IBackgroundSync background,
        DisplaySettings display,
        IServiceProvider services)
    {
        this.auth = auth;
        this.store = store;
        this.refresher = refresher;
        this.selection = selection;
        this.calendarSettings = calendarSettings;
        this.calendar = calendar;
        this.background = background;
        this.display = display;
        this.services = services;
        InitializeComponent();
        DetachOverlay(Sheet);
        DetachOverlay(LegendOverlay);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        nowTimer ??= CreateNowTimer();
        nowTimer.Start();
        Application.Current!.RequestedThemeChanged += OnThemeChanged;
        _ = this.RunSafelyAsync(InitializeAsync);
    }

    protected override void OnDisappearing()
    {
        nowTimer?.Stop();
        Application.Current!.RequestedThemeChanged -= OnThemeChanged;
        base.OnDisappearing();
    }

    private void OnThemeChanged(object? sender, AppThemeChangedEventArgs e)
    {
        Render();
    }

    protected override bool OnBackButtonPressed()
    {
        if (Sheet.IsOpen)
        {
            _ = this.RunSafelyAsync(CloseSheetAsync);
            return true;
        }

        if (!LegendOverlay.IsVisible)
        {
            return base.OnBackButtonPressed();
        }

        CloseLegend();
        return true;
    }

    /// <summary>
    /// The overlays are only part of the page while they are open. Keeping hidden full-screen overlays in the
    /// visual tree dimmed the page on Release builds on Android.
    /// </summary>
    private void AttachOverlay(View overlay)
    {
        if (!RootGrid.Children.Contains(overlay))
        {
            RootGrid.Children.Add(overlay);
        }
    }

    private void DetachOverlay(View overlay)
    {
        RootGrid.Children.Remove(overlay);
    }

    private static DateOnly StartOfWeek(DateOnly date) =>
        date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    private IDispatcherTimer CreateNowTimer()
    {
        IDispatcherTimer timer = Dispatcher.CreateTimer();
        timer.Interval = _nowInterval;
        timer.Tick += (_, _) => UpdateNow();
        return timer;
    }

    private void UpdateNow()
    {
        DateTimeOffset now = DateTimeOffset.Now;
        foreach (LessonItem item in items)
        {
            item.UpdateNow(now);
        }
    }

    /// <summary>
    /// Shows the saved copy at once. Data that was never loaded is fetched before showing; data that is merely
    /// old is refreshed in the background while the saved copy stays on screen.
    /// </summary>
    private async Task InitializeAsync()
    {
        if (!await auth.HasSessionAsync())
        {
            await Navigation.PushAsync(services.GetRequiredService<LoginPage>());
            return;
        }

        snapshot = await store.LoadAsync();
        RebuildGroups();
        if (calendarSettings.IsAutoEnabled)
        {
            background.Schedule();
        }

        if (snapshot.LastSyncedAt is not { } syncedAt)
        {
            await SyncAsync();
        }
        else if (DateTimeOffset.UtcNow - syncedAt > _staleAfter)
        {
            _ = this.RunSafelyAsync(SyncAsync);
        }
    }

    private void RebuildGroups()
    {
        groups = selection.Available(snapshot);
        selected = selection.Resolve(snapshot);
        Render();
    }

    private void Render()
    {
        IReadOnlyList<ScheduleEvent> events = selected is null
            ? []
            : ScheduleExpander.Expand(snapshot, selected, weekStart, weekStart.AddDays(7));

        List<DayGroup> days = [.. events
            .GroupBy(e => DateOnly.FromDateTime(e.Start.DateTime))
            .Select(g => new DayGroup(g.Key, g.Select(e => new LessonItem(e, display.TintCards))))];
        items = [.. days.SelectMany(day => day)];
        UpdateNow();
        DaysView.ItemsSource = days;

        WeekLabel.Text = $"{weekStart.ToString("d MMM", _russian)} — {weekStart.AddDays(6).ToString("d MMM", _russian)}";
        ParityLabel.Text = ScheduleExpander.WeekParity(snapshot, weekStart).ToLower(_russian);
        TitleLabel.Text = selected?.Display ?? "Расписание";
        UpdatedLabel.Text = snapshot.LastSyncedAt is { } synced
            ? $"Обновлено {synced.ToLocalTime():dd.MM HH:mm}{offlineNote}"
            : "Данных пока нет";
        SuggestionBanner.IsVisible = ShouldSuggestCalendar();
    }

    /// <summary>
    /// The first-launch suggestion: shown once, on a screen that already has data, until the user answers it.
    /// </summary>
    private bool ShouldSuggestCalendar() =>
        calendar.IsSupported
        && !calendarSettings.IsAutoEnabled
        && !calendarSettings.SuggestionHandled
        && snapshot.LastSyncedAt is not null;

    private async Task SyncAsync()
    {
        if (isSyncing)
        {
            return;
        }

        isSyncing = true;
        UpdatedLabel.Text = "Обновление…";
        try
        {
            snapshot = await refresher.RefreshAsync();
            offlineNote = "";
            RebuildGroups();
        }
        catch (AuthRequiredException)
        {
            auth.SignOut();
            await Navigation.PushAsync(services.GetRequiredService<LoginPage>());
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            Debug.WriteLine(exception);
            offlineNote = " · нет соединения";
            Render();
        }
        catch (KompasApiException exception)
        {
            Debug.WriteLine(exception);
            await DisplayAlertAsync("Не удалось обновить", exception.Message, "OK");
        }
        finally
        {
            isSyncing = false;
            Render();
        }
    }

    private async Task ChooseGroupAsync()
    {
        if (groups.Count == 0)
        {
            return;
        }

        string choice = await DisplayActionSheetAsync("Курс и группа", "Отмена", null, [.. groups.Select(g => g.Display)]);
        GroupChoice? picked = groups.FirstOrDefault(g => g.Display == choice);
        if (picked is null)
        {
            return;
        }

        selected = picked;
        selection.Save(picked);
        Render();
        await refresher.MirrorToCalendarAsync(snapshot);
    }

    private void OnGroupClicked(object? sender, EventArgs e)
    {
        _ = this.RunSafelyAsync(ChooseGroupAsync);
    }

    private void OnPreviousWeekClicked(object? sender, EventArgs e)
    {
        weekStart = weekStart.AddDays(-7);
        Render();
    }

    private void OnNextWeekClicked(object? sender, EventArgs e)
    {
        weekStart = weekStart.AddDays(7);
        Render();
    }

    private void OnTodayClicked(object? sender, EventArgs e)
    {
        weekStart = StartOfWeek(DateOnly.FromDateTime(DateTime.Today));
        Render();
    }

    private void OnSyncClicked(object? sender, EventArgs e)
    {
        _ = this.RunSafelyAsync(SyncAsync);
    }

    private void OnLessonSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not LessonItem item)
        {
            return;
        }

        DaysView.SelectedItem = null;
        AttachOverlay(Sheet);
        _ = this.RunSafelyAsync(() => Sheet.ShowAsync(item.Source));
    }

    private async Task CloseSheetAsync()
    {
        await Sheet.HideAsync();
        DetachOverlay(Sheet);
    }

    private void OnSheetCloseRequested(object? sender, EventArgs e)
    {
        _ = this.RunSafelyAsync(CloseSheetAsync);
    }

    private void OnLegendClicked(object? sender, EventArgs e)
    {
        LegendOverlay.BackgroundColor = Color.FromArgb("#99000000");
        AttachOverlay(LegendOverlay);
        LegendOverlay.IsVisible = true;
    }

    private void CloseLegend()
    {
        LegendOverlay.IsVisible = false;
        DetachOverlay(LegendOverlay);
    }

    private void OnLegendClosed(object? sender, EventArgs e)
    {
        CloseLegend();
    }

    private void OnSignOutClicked(object? sender, EventArgs e)
    {
        auth.SignOut();
        store.Clear();
        selection.Clear();
        calendarSettings.Reset();
        background.Cancel();
        _ = this.RunSafelyAsync(calendar.RemoveAsync);
        snapshot = new ScheduleSnapshot();
        RebuildGroups();
        _ = this.RunSafelyAsync(() => Navigation.PushAsync(services.GetRequiredService<LoginPage>()));
    }

    private void OnSettingsClicked(object? sender, EventArgs e)
    {
        _ = this.RunSafelyAsync(() => Navigation.PushAsync(services.GetRequiredService<SettingsPage>()));
    }

    private void OnSuggestionLaterClicked(object? sender, EventArgs e)
    {
        calendarSettings.SuggestionHandled = true;
        SuggestionBanner.IsVisible = false;
    }

    private void OnSuggestionSetupClicked(object? sender, EventArgs e)
    {
        OnSuggestionLaterClicked(sender, e);
        OnSettingsClicked(sender, e);
    }
}
