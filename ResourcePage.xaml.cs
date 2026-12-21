using CaptainsKompasSchedule.Models;
using CaptainsKompasSchedule.Services;
using CaptainsKompasSchedule.ViewModels;

namespace CaptainsKompasSchedule;

/// <summary>
/// The schedule of one teacher or room by week, built from the full schedule data.
/// </summary>
public partial class ResourcePage : ContentPage
{
    private static readonly TimeSpan _moscowOffset = TimeSpan.FromHours(3);

    private readonly ResourceCatalog catalog;

    private readonly ScheduleRefresher refresher;

    private readonly AppSettings settings;

    private readonly IServiceProvider services;

    private ResourceKind kind;

    private string name = "";

    private ResourceIndex? index;

    public ResourcePage(ResourceCatalog catalog, ScheduleRefresher refresher, AppSettings settings, IServiceProvider services)
    {
        this.catalog = catalog;
        this.refresher = refresher;
        this.settings = settings;
        this.services = services;
        InitializeComponent();
        Week.Source = BuildDays;
        Week.ResourceRequested += OnResourceRequested;
    }

    public void Load(ResourceKind kind, string name)
    {
        this.kind = kind;
        this.name = name;
        Title = name;
        Week.ShowToday();
    }

    protected override bool OnBackButtonPressed()
    {
        if (!Week.IsSheetOpen)
        {
            return base.OnBackButtonPressed();
        }

        _ = this.RunSafelyAsync(Week.CloseSheetAsync);
        return true;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _ = this.RunSafelyAsync(ShowAsync);
    }

    private async Task ShowAsync()
    {
        index = await catalog.LoadAsync();
        Week.Reload();
    }

    private async Task RefreshAsync()
    {
        ErrorLabel.IsVisible = false;
        try
        {
            await refresher.RefreshAllAsync();
            index = await catalog.LoadAsync();
            Week.Reload();
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            ShowError("Нет соединения");
        }
        catch (KompasApiException exception)
        {
            ShowError(exception.Message);
        }
    }

    private void ShowError(string message)
    {
        ErrorLabel.Text = message;
        ErrorLabel.IsVisible = true;
    }

    private static DateTimeOffset At(DateOnly date) => new(date.ToDateTime(TimeOnly.MinValue), _moscowOffset);

    private IReadOnlyList<DayGroup> BuildDays(DateOnly weekStart)
    {
        if (index is null)
        {
            return [];
        }

        DateTimeOffset now = DateTimeOffset.Now;
        return
        [
            .. index.For(kind, name, At(weekStart), At(weekStart.AddDays(7)))
                .GroupBy(lesson => DateOnly.FromDateTime(lesson.Start.DateTime))
                .Select(day => new DayGroup(day.Key, day.Select(lesson => ToItem(lesson, now))))
        ];
    }

    private LessonItem ToItem(IndexedLesson lesson, DateTimeOffset now)
    {
        string teachers = string.Join(", ", lesson.Teachers);
        string groups = string.Join(", ", lesson.Groups);
        ScheduleEvent entry = new("", lesson.Title, lesson.Start, lesson.End, teachers, lesson.Room, lesson.Kind, lesson.Format)
        {
            Extra = lesson.Extra,
            Creator = groups,
            Visibility = "course"
        };
        string subtitle = kind == ResourceKind.Teacher
            ? groups
            : string.Join(" · ", new[] { teachers, groups }.Where(part => part.Length > 0));
        LessonItem item = new(entry, settings.TintCards, subtitle, showRoom: kind == ResourceKind.Teacher);
        item.UpdateNow(now);
        return item;
    }

    private void OnResourceRequested(object? sender, ResourceRequest request)
    {
        _ = this.RunSafelyAsync(async () =>
        {
            await Week.CloseSheetAsync();
            ResourcePage page = services.GetRequiredService<ResourcePage>();
            page.Load(request.Kind, request.Name);
            await Navigation.PushAsync(page);
        });
    }

    private void OnTodayClicked(object? sender, EventArgs e)
    {
        Week.ShowToday();
    }

    private void OnRefreshClicked(object? sender, EventArgs e)
    {
        _ = this.RunSafelyAsync(RefreshAsync);
    }
}
