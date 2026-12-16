using System.Globalization;
using CaptainsKompasSchedule.Models;
using CaptainsKompasSchedule.Services;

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

    private DateOnly weekStart = StartOfWeek(DateOnly.FromDateTime(DateTime.Today));

    private string offlineNote = "";

    public MainPage(
        SupabaseAuth auth, ScheduleStore store, ScheduleSyncService sync, IServiceProvider services)
    {
        this.auth = auth;
        this.store = store;
        this.sync = sync;
        this.services = services;
        InitializeComponent();
    }

    private GroupChoice? SelectedGroup => GroupPicker.SelectedIndex >= 0 ? groups[GroupPicker.SelectedIndex] : null;

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _ = this.RunSafelyAsync(InitializeAsync);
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

    private void RebuildGroups()
    {
        groups = ScheduleExpander.Groups(snapshot, DateOnly.FromDateTime(DateTime.Today));
        string saved = Preferences.Default.Get(GroupPreferenceKey, "");
        int index = Math.Max(0, ((List<GroupChoice>)[.. groups]).FindIndex(g => g.Key == saved));

        GroupPicker.SelectedIndexChanged -= OnGroupChanged;
        GroupPicker.ItemsSource = groups.Select(g => g.Display).ToList();
        GroupPicker.SelectedIndex = groups.Count > 0 ? index : -1;
        GroupPicker.SelectedIndexChanged += OnGroupChanged;
        Render();
    }

    private void Render()
    {
        GroupChoice? group = SelectedGroup;
        DaysView.ItemsSource = group is null
            ? new List<DayGroup>()
            : ScheduleExpander.Expand(snapshot, group, weekStart, weekStart.AddDays(7))
                .GroupBy(e => DateOnly.FromDateTime(e.Start.DateTime))
                .Select(g => new DayGroup(g.Key, g))
                .ToList();

        WeekLabel.Text = $"{weekStart.ToString("d MMM", _russian)} — {weekStart.AddDays(6).ToString("d MMM", _russian)}";
        StatusLabel.Text = snapshot.LastSyncedAt is { } synced
            ? $"Сохранено офлайн · обновлено {synced.ToLocalTime():dd.MM HH:mm}{offlineNote}"
            : "Данных пока нет";
    }

    private async Task SyncAsync()
    {
        SyncButton.IsEnabled = false;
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
        catch (HttpRequestException)
        {
            offlineNote = " · нет соединения";
            Render();
        }
        catch (KompasApiException exception)
        {
            await DisplayAlertAsync("Не удалось обновить", exception.Message, "OK");
        }
        finally
        {
            SyncButton.IsEnabled = true;
        }
    }

    private void OnGroupChanged(object? sender, EventArgs e)
    {
        if (SelectedGroup is { } group)
        {
            Preferences.Default.Set(GroupPreferenceKey, group.Key);
        }

        Render();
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

    private void OnSyncClicked(object? sender, EventArgs e)
    {
        _ = this.RunSafelyAsync(SyncAsync);
    }

    private void OnSignOutClicked(object? sender, EventArgs e)
    {
        auth.SignOut();
        store.Clear();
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
        GroupChoice? group = SelectedGroup;
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        IReadOnlyList<ScheduleEvent> upcoming = group is null
            ? []
            : ScheduleExpander.Expand(snapshot, group, today, today.AddDays(180));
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
