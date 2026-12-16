using System.Diagnostics;
using System.Globalization;
using CaptainsKompasSchedule.Models;
using CaptainsKompasSchedule.Services;
using CaptainsKompasSchedule.ViewModels;

namespace CaptainsKompasSchedule;

public partial class MainPage : ContentPage
{
    private const string GroupPreferenceKey = "kompas.group";

    private static readonly CultureInfo _russian = CultureInfo.GetCultureInfo("ru-RU");

    private readonly SupabaseAuth auth;

    private readonly ScheduleStore store;

    private readonly ScheduleSyncService sync;

    private readonly IServiceProvider services;

    private ScheduleSnapshot snapshot = new();

    private IReadOnlyList<GroupChoice> groups = [];

    private GroupChoice? selected;

    private DateOnly weekStart = StartOfWeek(DateOnly.FromDateTime(DateTime.Today));

    private string offlineNote = "";

    private bool isSyncing;

    public MainPage(
        SupabaseAuth auth, ScheduleStore store, ScheduleSyncService sync, IServiceProvider services)
    {
        this.auth = auth;
        this.store = store;
        this.sync = sync;
        this.services = services;
        InitializeComponent();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _ = this.RunSafelyAsync(InitializeAsync);
    }

    protected override bool OnBackButtonPressed()
    {
        if (Sheet.IsOpen)
        {
            _ = this.RunSafelyAsync(Sheet.HideAsync);
            return true;
        }

        if (!LegendOverlay.IsVisible)
        {
            return base.OnBackButtonPressed();
        }

        LegendOverlay.IsVisible = false;
        return true;
    }

    private static DateOnly StartOfWeek(DateOnly date) =>
        date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    private async Task InitializeAsync()
    {
        if (!await auth.HasSessionAsync())
        {
            await Navigation.PushAsync(services.GetRequiredService<LoginPage>());
            return;
        }

        snapshot = await store.LoadAsync();
        RebuildGroups();
        if (snapshot.LastSyncedAt is null)
        {
            await SyncAsync();
        }
    }

    /// <summary>
    /// Picks the group to show: the one the user chose last time, else the student's own group from the site,
    /// else the first one available.
    /// </summary>
    private void RebuildGroups()
    {
        groups = ScheduleExpander.Groups(snapshot, DateOnly.FromDateTime(DateTime.Today));
        string saved = Preferences.Default.Get(GroupPreferenceKey, "");
        selected = groups.FirstOrDefault(g => g.Key == saved)
            ?? groups.FirstOrDefault(g => g == snapshot.Profile?.Choice)
            ?? groups.FirstOrDefault();
        Render();
    }

    private void Render()
    {
        IReadOnlyList<ScheduleEvent> events = selected is null
            ? []
            : ScheduleExpander.Expand(snapshot, selected, weekStart, weekStart.AddDays(7));

        DaysView.ItemsSource = events
            .GroupBy(e => DateOnly.FromDateTime(e.Start.DateTime))
            .Select(g => new DayGroup(g.Key, g.Select(e => new LessonItem(e))))
            .ToList();

        WeekLabel.Text = $"{weekStart.ToString("d MMM", _russian)} — {weekStart.AddDays(6).ToString("d MMM", _russian)}";
        ParityLabel.Text = ScheduleExpander.WeekParity(snapshot, weekStart).ToLower(_russian);
        TitleLabel.Text = selected?.Display ?? "Расписание";
        UpdatedLabel.Text = snapshot.LastSyncedAt is { } synced
            ? $"Обновлено {synced.ToLocalTime():dd.MM HH:mm}{offlineNote}"
            : "Данных пока нет";
    }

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
            snapshot = await sync.SyncAsync();
            offlineNote = "";
            RebuildGroups();
        }
        catch (AuthRequiredException)
        {
            auth.SignOut();
            await Navigation.PushAsync(services.GetRequiredService<LoginPage>());
        }
        catch (HttpRequestException exception)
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
        Preferences.Default.Set(GroupPreferenceKey, picked.Key);
        Render();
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
        _ = this.RunSafelyAsync(() => Sheet.ShowAsync(item.Source));
    }

    private void OnSheetCloseRequested(object? sender, EventArgs e)
    {
        _ = this.RunSafelyAsync(Sheet.HideAsync);
    }

    private void OnLegendClicked(object? sender, EventArgs e)
    {
        LegendOverlay.BackgroundColor = Color.FromArgb("#99000000");
        LegendOverlay.IsVisible = true;
    }

    private void OnLegendClosed(object? sender, EventArgs e)
    {
        LegendOverlay.IsVisible = false;
    }

    private void OnSignOutClicked(object? sender, EventArgs e)
    {
        auth.SignOut();
        store.Clear();
        Preferences.Default.Remove(GroupPreferenceKey);
        snapshot = new ScheduleSnapshot();
        RebuildGroups();
        _ = this.RunSafelyAsync(() => Navigation.PushAsync(services.GetRequiredService<LoginPage>()));
    }

    private void OnExportClicked(object? sender, EventArgs e)
    {
        _ = this.RunSafelyAsync(ExportAsync);
    }

    private async Task ExportAsync()
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        IReadOnlyList<ScheduleEvent> upcoming = selected is null
            ? []
            : ScheduleExpander.Expand(snapshot, selected, today, today.AddDays(180));
        if (upcoming.Count == 0)
        {
            await DisplayAlertAsync("Экспорт", "Нет занятий для экспорта", "OK");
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
