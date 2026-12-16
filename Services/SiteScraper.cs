using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using CaptainsKompasSchedule.Models;

namespace CaptainsKompasSchedule.Services;

/// <summary>
/// Reads the week currently rendered by captains-kompas.ru/schedule out of the page DOM. The site has no
/// public API, so the user logs in inside the WebView and the page itself is the only data source.
/// </summary>
public static partial class SiteScraper
{
    public const string ScheduleUrl = "https://captains-kompas.ru/schedule";

    public const string ExtractScript = """
        (function () {
          var region = document.querySelector('[aria-label="Недельная сетка расписания"]');
          if (!region) { return JSON.stringify({ ok: false }); }
          var center = function (el) { var r = el.getBoundingClientRect(); return r.left + r.width / 2; };
          var days = ['Пн', 'Вт', 'Ср', 'Чт', 'Пт', 'Сб', 'Вс'];
          var headers = Array.from(region.querySelectorAll('*'))
            .filter(function (el) { return el.children.length === 0 && days.indexOf(el.textContent.trim()) >= 0; })
            .map(center);
          var items = Array.from(region.querySelectorAll('button[aria-label]')).map(function (b) {
            return { label: b.getAttribute('aria-label'), x: center(b) };
          });
          var leaves = Array.from(document.querySelectorAll('main *')).filter(function (el) { return el.children.length === 0; });
          var range = leaves.map(function (el) { return el.parentElement.textContent.trim(); })
            .find(function (t) { return /^\d{1,2}\s+\S+\s+—\s+\d{1,2}\s+\S+$/.test(t); }) || '';
          var yearMatch = leaves.map(function (el) { return el.parentElement.textContent.trim().match(/^(20\d\d)\b/); })
            .find(function (m) { return m; });
          var group = document.querySelector('[aria-label="Курс и группа"]');
          var groupText = group && group.selectedOptions && group.selectedOptions.length
            ? group.selectedOptions[0].textContent
            : (group ? group.textContent : '');
          return JSON.stringify({
            ok: true, headers: headers, items: items, range: range,
            year: yearMatch ? yearMatch[1] : '', group: (groupText || '').trim()
          });
        })()
        """;

    private static readonly TimeSpan MoscowOffset = TimeSpan.FromHours(3);

    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

    public sealed record WeekResult(string Group, DateOnly WeekStart, IReadOnlyList<ScheduleEvent> Events);

    /// <summary>
    /// Parses the JSON produced by <see cref="ExtractScript"/>. Returns null when the page is not a
    /// schedule page (for example the login form is still shown).
    /// </summary>
    public static WeekResult? Parse(string? scriptResult)
    {
        string? json = Unwrap(scriptResult);
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        if (!root.GetProperty("ok").GetBoolean())
        {
            return null;
        }

        double[] headers = [.. root.GetProperty("headers").EnumerateArray().Select(e => e.GetDouble()).Order()];
        Match range = RangeRegex().Match(root.GetProperty("range").GetString() ?? "");
        if (headers.Length == 0 || !range.Success)
        {
            return null;
        }

        int year = int.TryParse(root.GetProperty("year").GetString(), out int parsedYear)
            ? parsedYear
            : DateTime.Now.Year;
        DateOnly weekStart = DateOnly.ParseExact(
            $"{range.Groups[1].Value} {range.Groups[2].Value} {year}", "d MMMM yyyy", Russian);
        string group = root.GetProperty("group").GetString() ?? "";

        List<ScheduleEvent> events = [];
        foreach (JsonElement item in root.GetProperty("items").EnumerateArray())
        {
            double x = item.GetProperty("x").GetDouble();
            int column = Math.Max(0, headers.Count(h => h <= x) - 1);
            string label = item.GetProperty("label").GetString() ?? "";
            ScheduleEvent? parsed = ParseLabel(label, group, weekStart.AddDays(column));
            if (parsed is not null)
            {
                events.Add(parsed);
            }
        }

        return new WeekResult(group, weekStart, events);
    }

    /// <summary>
    /// Parses labels like "Экономическая теория. Ч1. 09:50–11:25. Орлова В.Г.. Ауд. 404".
    /// </summary>
    public static ScheduleEvent? ParseLabel(string label, string group, DateOnly date)
    {
        Match match = LabelRegex().Match(label);
        if (!match.Success)
        {
            return null;
        }

        string rest = match.Groups[4].Value.Trim();
        string room = "";
        Match roomMatch = RoomRegex().Match(rest);
        if (roomMatch.Success)
        {
            room = roomMatch.Value;
            rest = rest[..roomMatch.Index].Trim();
        }

        string teacher = rest.EndsWith("..") ? rest[..^1] : rest;
        return new ScheduleEvent(
            group,
            match.Groups[1].Value.Trim(),
            At(date, match.Groups[2].Value),
            At(date, match.Groups[3].Value),
            teacher,
            room);
    }

    private static DateTimeOffset At(DateOnly date, string time) =>
        new(date.ToDateTime(TimeOnly.ParseExact(time, "HH:mm", CultureInfo.InvariantCulture)), MoscowOffset);

    /// <summary>
    /// Android returns the script result as a JSON string literal, other platforms return it raw.
    /// </summary>
    private static string? Unwrap(string? value)
    {
        if (value is not null && value.StartsWith('"'))
        {
            return JsonSerializer.Deserialize<string>(value);
        }

        return value;
    }

    [GeneratedRegex(@"^(.*?)\.\s+(\d{2}:\d{2})[–-](\d{2}:\d{2})\.?\s*(.*)$")]
    private static partial Regex LabelRegex();

    [GeneratedRegex(@"(Ауд\.\s*\S+|онлайн)$")]
    private static partial Regex RoomRegex();

    [GeneratedRegex(@"^(\d{1,2})\s+(\S+)\s+—")]
    private static partial Regex RangeRegex();
}
