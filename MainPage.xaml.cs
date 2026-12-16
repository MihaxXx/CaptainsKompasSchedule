using System.Globalization;
using CaptainsKompasSchedule.Models;
using CaptainsKompasSchedule.Services;

namespace CaptainsKompasSchedule;

public partial class MainPage : ContentPage
{
    private const string GroupPreferenceKey = "kompas.group";

    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

    private readonly SupabaseAuth _auth;

    private readonly ScheduleStore _store;

    private readonly ScheduleSyncService _sync;

    private readonly IServiceProvider _services;

    private ScheduleSnapshot _snapshot = new();

    private IReadOnlyList<GroupChoice> _groups = [];

    private DateOnly _weekStart = StartOfWeek(DateOnly.FromDateTime(DateTime.Today));

    private string _offlineNote = "";

    public MainPage(
        SupabaseAuth auth, ScheduleStore store, ScheduleSyncService sync, IServiceProvider services)
    {
        _auth = auth;
        _store = store;
        _sync = sync;
        _services = services;
        InitializeComponent();
    }

    private GroupChoice? SelectedGroup => GroupPicker.SelectedIndex >= 0 ? _groups[GroupPicker.SelectedIndex] : null;

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _ = this.RunSafelyAsync(InitializeAsync);
    }

    private static DateOnly StartOfWeek(DateOnly date) =>
        date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    private async Task InitializeAsync()
    {
        if (!await _auth.HasSessionAsync())
        {
            await Navigation.PushAsync(_services.GetRequiredService<LoginPage>());
            return;
        }

        _snapshot = await _store.LoadAsync();
        RebuildGroups();
        if (_snapshot.LastSyncedAt is null)
        {
            await SyncAsync();
        }
    }

    private void RebuildGroups()
    {
        _groups = ScheduleExpander.Groups(_snapshot, DateOnly.FromDateTime(DateTime.Today));
        string saved = Preferences.Default.Get(GroupPreferenceKey, "");
        int index = Math.Max(0, ((List<GroupChoice>)[.. _groups]).FindIndex(g => g.Key == saved));

        GroupPicker.SelectedIndexChanged -= OnGroupChanged;
        GroupPicker.ItemsSource = _groups.Select(g => g.Display).ToList();
        GroupPicker.SelectedIndex = _groups.Count > 0 ? index : -1;
        GroupPicker.SelectedIndexChanged += OnGroupChanged;
        Render();
    }

    private void Render()
    {
        GroupChoice? group = SelectedGroup;
        DaysView.ItemsSource = group is null
            ? new List<DayGroup>()
            : ScheduleExpander.Expand(_snapshot, group, _weekStart, _weekStart.AddDays(7))
                .GroupBy(e => DateOnly.FromDateTime(e.Start.DateTime))
                .Select(g => new DayGroup(g.Key, g))
                .ToList();

        WeekLabel.Text = $"{_weekStart.ToString("d MMM", Russian)} — {_weekStart.AddDays(6).ToString("d MMM", Russian)}";
        StatusLabel.Text = _snapshot.LastSyncedAt is { } synced
            ? $"Сохранено офлайн · обновлено {synced.ToLocalTime():dd.MM HH:mm}{_offlineNote}"
            : "Данных пока нет";
    }

    private async Task SyncAsync()
    {
        SyncButton.IsEnabled = false;
        try
        {
            _snapshot = await _sync.SyncAsync();
            _offlineNote = "";
            RebuildGroups();
        }
        catch (AuthRequiredException)
        {
            _auth.SignOut();
            await Navigation.PushAsync(_services.GetRequiredService<LoginPage>());
        }
        catch (HttpRequestException)
        {
            _offlineNote = " · нет соединения";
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
        _ = this.RunSafelyAsync(SyncAsync);
    }

    private void OnSignOutClicked(object? sender, EventArgs e)
    {
        _auth.SignOut();
        _store.Clear();
        _snapshot = new ScheduleSnapshot();
        RebuildGroups();
        _ = this.RunSafelyAsync(() => Navigation.PushAsync(_services.GetRequiredService<LoginPage>()));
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
            : ScheduleExpander.Expand(_snapshot, group, today, today.AddDays(180));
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
