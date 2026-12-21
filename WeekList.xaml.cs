using System.Globalization;
using CaptainsKompasSchedule.Services;
using CaptainsKompasSchedule.ViewModels;

namespace CaptainsKompasSchedule;

/// <summary>
/// A week of lessons grouped by day, with the arrows to move between weeks and the details sheet of a tapped
/// lesson. The owner supplies what a week contains through <see cref="Source"/>, so the group schedule and the
/// teacher and room schedules share it.
/// </summary>
public partial class WeekList : ContentView
{
    private static readonly CultureInfo _russian = CultureInfo.GetCultureInfo("ru-RU");

    public WeekList()
    {
        InitializeComponent();
        Root.Children.Remove(Sheet);
    }

    /// <summary>
    /// Raised when the user taps a teacher or room in the details sheet.
    /// </summary>
    public event EventHandler<ResourceRequest>? ResourceRequested;

    /// <summary>
    /// Builds the days of the week that starts on the given Monday.
    /// </summary>
    public Func<DateOnly, IReadOnlyList<DayGroup>>? Source { get; set; }

    /// <summary>
    /// The text of the chip next to the dates for the week starting on the given Monday; null hides the chip.
    /// </summary>
    public Func<DateOnly, string?>? Chip { get; set; }

    /// <summary>
    /// A view shown between the week bar and the list. The slot takes no room while the view is hidden.
    /// </summary>
    public View? Header
    {
        get => HeaderSlot.Content;
        set
        {
            HeaderSlot.Content = value;
            if (value is null)
            {
                return;
            }

            HeaderSlot.IsVisible = value.IsVisible;
            value.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(IsVisible))
                {
                    HeaderSlot.IsVisible = value.IsVisible;
                }
            };
        }
    }

    public bool IsSheetOpen => Sheet.IsOpen;

    public DateOnly WeekStart { get; private set; } = ScheduleExpander.StartOfWeek(DateOnly.FromDateTime(DateTime.Today));

    /// <summary>
    /// Rebuilds the shown week from <see cref="Source"/>.
    /// </summary>
    public void Reload()
    {
        WeekLabel.Text = $"{WeekStart.ToString("d MMM", _russian)} — {WeekStart.AddDays(6).ToString("d MMM", _russian)}";
        string? chip = Chip?.Invoke(WeekStart);
        ParityChip.IsVisible = chip is not null;
        ParityLabel.Text = chip ?? "";
        DaysView.ItemsSource = Source?.Invoke(WeekStart) ?? [];
    }

    /// <summary>
    /// Closes the details sheet. The sheet is only part of the layout while it is open: a hidden full-screen
    /// overlay dimmed the page on Release builds on Android.
    /// </summary>
    public async Task CloseSheetAsync()
    {
        await Sheet.HideAsync();
        Root.Children.Remove(Sheet);
    }

    public void ShowToday()
    {
        WeekStart = ScheduleExpander.StartOfWeek(DateOnly.FromDateTime(DateTime.Today));
        Reload();
    }

    private void OnPreviousWeekClicked(object? sender, EventArgs e)
    {
        WeekStart = WeekStart.AddDays(-7);
        Reload();
    }

    private void OnNextWeekClicked(object? sender, EventArgs e)
    {
        WeekStart = WeekStart.AddDays(7);
        Reload();
    }

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not LessonItem item)
        {
            return;
        }

        DaysView.SelectedItem = null;
        if (!Root.Children.Contains(Sheet))
        {
            Root.Children.Add(Sheet);
        }

        RunSafely(() => Sheet.ShowAsync(item.Source));
    }

    private void OnSheetCloseRequested(object? sender, EventArgs e)
    {
        RunSafely(CloseSheetAsync);
    }

    private void OnSheetResourceRequested(object? sender, ResourceRequest request)
    {
        ResourceRequested?.Invoke(this, request);
    }

    private void RunSafely(Func<Task> action)
    {
        Element? element = Parent;
        while (element is not null and not Page)
        {
            element = element.Parent;
        }

        if (element is Page page)
        {
            _ = page.RunSafelyAsync(action);
        }
    }
}
