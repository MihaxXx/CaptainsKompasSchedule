using System.Globalization;
using CaptainsKompasSchedule.Models;
using CaptainsKompasSchedule.ViewModels;

namespace CaptainsKompasSchedule;

/// <summary>
/// A teacher or room the user asked to see the schedule of.
/// </summary>
public sealed record ResourceRequest(ResourceKind Kind, string Name);

/// <summary>
/// A bottom sheet laid over the schedule that lists the facts the site's lesson dialog shows. It is an overlay
/// of the page, not a modal page, because a full-screen modal hides the schedule behind it on Android.
/// </summary>
public partial class LessonSheet : ContentView
{
    private const uint SlideMilliseconds = 180;

    private static readonly CultureInfo _russian = CultureInfo.GetCultureInfo("ru-RU");

    public LessonSheet()
    {
        InitializeComponent();
        SwipeGestureRecognizer swipe = new() { Direction = SwipeDirection.Down };
        swipe.Swiped += OnClose;
        Card.GestureRecognizers.Add(swipe);
    }

    /// <summary>
    /// Raised when the user taps outside the sheet or swipes it down; the owner decides how to close it.
    /// </summary>
    public event EventHandler? CloseRequested;

    /// <summary>
    /// Raised when the user taps a teacher or room; the owner decides what to show.
    /// </summary>
    public event EventHandler<ResourceRequest>? ResourceRequested;

    public bool IsOpen => IsVisible;

    public async Task ShowAsync(ScheduleEvent lesson)
    {
        KindStyle style = KindStyle.For(lesson.Kind);
        KindChip.BackgroundColor = style.ChipBackground;
        KindLabel.Text = style.Label.ToUpperInvariant();
        KindLabel.TextColor = ThemeColor("Gray900", "White");
        TitleLabel.Text = lesson.Title;

        Rows.Clear();
        string day = lesson.Start.ToString("dddd, d MMMM", _russian);
        AddRow("Когда", $"{char.ToUpper(day[0], _russian)}{day[1..]}, {lesson.Start:HH:mm}–{lesson.End:HH:mm}");
        if (lesson.Room == "онлайн")
        {
            AddRow("Где", lesson.Room);
        }
        else
        {
            AddLinks("Где", ResourceKind.Room, [lesson.Room]);
        }

        AddLinks("Преподаватель", ResourceKind.Teacher, lesson.Teacher.Split(", "));
        AddRow("Формат", lesson.Format);
        AddRow("Дополнительно", lesson.Extra);
        AddRow("Курс", lesson.Course.Length > 0 ? GroupChoice.CourseTitle(lesson.Course) : "");
        AddRow("Кто создал", lesson.Creator);
        foreach (string participant in lesson.Participants)
        {
            AddRow("С кем", participant);
        }

        AddRow("Статус", StatusText(lesson.Status));
        AddRow("Видимость", VisibilityText(lesson.Visibility));
        AddRow("Заметка", lesson.Note);

        Card.TranslationY = 600;
        Scrim.BackgroundColor = Color.FromArgb("#66000000");
        IsVisible = true;
        await Card.TranslateToAsync(0, 0, SlideMilliseconds, Easing.CubicOut);
    }

    public async Task HideAsync()
    {
        if (!IsVisible)
        {
            return;
        }

        await Card.TranslateToAsync(0, Card.Height, SlideMilliseconds, Easing.CubicIn);
        IsVisible = false;
        Scrim.BackgroundColor = Colors.Transparent;
    }

    private static string StatusText(string status) => status switch
    {
        "" => "",
        "pending" => "Приглашение без ответа",
        "accepted" => "Принято",
        _ => "Отклонено"
    };

    private static string VisibilityText(string visibility) => visibility switch
    {
        "private" => "Только участники",
        "course" => "Вся группа курса",
        _ => "Все"
    };

    private static Color ThemeColor(string light, string dark) =>
        (Color)Application.Current!.Resources[Application.Current.RequestedTheme == AppTheme.Dark ? dark : light];

    private void AddRow(string caption, string value)
    {
        if (value.Length > 0)
        {
            AddRow(caption, new Label { Text = value, FontSize = 15 });
        }
    }

    private void AddLinks(string caption, ResourceKind kind, IEnumerable<string> names)
    {
        string[] items = [.. names.Where(name => name.Length > 0)];
        if (items.Length == 0)
        {
            return;
        }

        VerticalStackLayout column = new() { Spacing = 4 };
        foreach (string name in items)
        {
            Label link = new()
            {
                Text = name,
                FontSize = 15,
                TextDecorations = TextDecorations.Underline,
                TextColor = ThemeColor("AccentDark", "Accent")
            };
            TapGestureRecognizer tap = new();
            tap.Tapped += (_, _) => ResourceRequested?.Invoke(this, new ResourceRequest(kind, name));
            link.GestureRecognizers.Add(tap);
            column.Add(link);
        }

        AddRow(caption, column);
    }

    private void AddRow(string caption, View value)
    {
        Grid row = new() { ColumnDefinitions = [new ColumnDefinition(124), new ColumnDefinition(GridLength.Star)] };
        row.Add(new Label
        {
            Text = caption,
            FontSize = 13,
            FontAttributes = FontAttributes.Bold,
            VerticalOptions = LayoutOptions.Start,
            TextColor = ThemeColor("AccentDark", "Accent")
        });
        row.Add(value, 1);
        Rows.Add(row);
    }

    private void OnClose(object? sender, EventArgs e)
    {
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }
}
