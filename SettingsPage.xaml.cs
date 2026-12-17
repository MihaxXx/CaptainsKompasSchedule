using System.Diagnostics;
using CaptainsKompasSchedule.Models;
using CaptainsKompasSchedule.Services;

namespace CaptainsKompasSchedule;

/// <summary>
/// Calendar sync settings. Every result, including problems, is shown on the screen itself; the only prompt the
/// user may see is the system's own permission request.
/// </summary>
public partial class SettingsPage : ContentPage
{
    private readonly CalendarSettings settings;

    private readonly ICalendarSync calendar;

    private readonly IBackgroundSync background;

    private readonly ScheduleStore store;

    private readonly ScheduleRefresher refresher;

    private bool isChangingSwitch;

    public SettingsPage(
        CalendarSettings settings,
        ICalendarSync calendar,
        IBackgroundSync background,
        ScheduleStore store,
        ScheduleRefresher refresher)
    {
        this.settings = settings;
        this.calendar = calendar;
        this.background = background;
        this.store = store;
        this.refresher = refresher;
        InitializeComponent();

        CalendarCard.IsVisible = calendar.IsSupported;
        UnsupportedLabel.IsVisible = !calendar.IsSupported;
        SetSwitch(settings.IsAutoEnabled);
        ShowStatus();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        SetSwitch(settings.IsAutoEnabled);
        ShowStatus();
    }

    private void SetSwitch(bool isOn)
    {
        isChangingSwitch = true;
        AutoSwitch.IsToggled = isOn;
        isChangingSwitch = false;
    }

    private void ShowStatus()
    {
        string state = settings.IsAutoEnabled ? "Автообновление включено" : "Автообновление выключено";
        StatusLabel.Text = settings.LastWrittenAt is { } writtenAt
            ? $"{state}. Последняя запись: {writtenAt.ToLocalTime():dd.MM HH:mm}, занятий: {settings.LastWrittenCount}."
            : $"{state}. В календарь ещё ничего не записано.";

        ErrorLabel.Text = settings.LastError;
        ErrorLabel.IsVisible = settings.LastError.Length > 0;
    }

    private void ShowPermissionDenied()
    {
        ErrorLabel.Text = "Нет доступа к календарю. Разрешите его в настройках системы.";
        ErrorLabel.IsVisible = true;
        SystemSettingsButton.IsVisible = true;
    }

    private void SetBusy(bool isBusy)
    {
        Busy.IsRunning = isBusy;
        Busy.IsVisible = isBusy;
        SyncButton.IsEnabled = !isBusy;
        AutoSwitch.IsEnabled = !isBusy;
    }

    /// <summary>
    /// Asks for the permission when needed and writes the calendar. Returns false when access was refused.
    /// </summary>
    private async Task<bool> WriteNowAsync()
    {
        SystemSettingsButton.IsVisible = false;
        if (!await CalendarPermission.EnsureAsync())
        {
            ShowPermissionDenied();
            return false;
        }

        SetBusy(true);
        try
        {
            ScheduleSnapshot snapshot = await store.LoadAsync();
            if (snapshot.LastSyncedAt is null)
            {
                settings.RecordFailure("Расписание ещё не загружено. Откройте главный экран и обновите его.");
            }
            else
            {
                await refresher.WriteToCalendarAsync(snapshot);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Debug.WriteLine(exception);
            settings.RecordFailure("Не удалось записать в календарь");
        }
        finally
        {
            SetBusy(false);
            ShowStatus();
        }

        return true;
    }

    private async Task SetAutoAsync(bool enable)
    {
        if (!enable)
        {
            settings.IsAutoEnabled = false;
            background.Cancel();
            ShowStatus();
            return;
        }

        if (!await WriteNowAsync())
        {
            SetSwitch(false);
            return;
        }

        settings.IsAutoEnabled = true;
        background.Schedule();
        ShowStatus();
    }

    private void OnAutoToggled(object? sender, ToggledEventArgs e)
    {
        if (isChangingSwitch)
        {
            return;
        }

        _ = this.RunSafelyAsync(() => SetAutoAsync(e.Value));
    }

    private void OnSyncNowClicked(object? sender, EventArgs e)
    {
        _ = this.RunSafelyAsync(WriteNowAsync);
    }

    private void OnSystemSettingsClicked(object? sender, EventArgs e)
    {
        AppInfo.Current.ShowSettingsUI();
    }
}
