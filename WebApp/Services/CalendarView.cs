using System.Globalization;
using SiteEngine.Entities;
using SiteEngine.Enums;

namespace WebApp.Services;

// The Calendar page's views, like Google Calendar's but only three (md/LaunchFocus.md,
// "The Calendar"): List (every date from the chosen day on), Week and Month. This holds
// the date arithmetic and the placing of dated items on days, so the page only draws.
public enum CalendarMode { List, Week, Month }

// One dated item on one day. A multi-day event has one per day it covers (Continues on
// all but its first); a to-do sits on its due date only.
public sealed record CalendarEntry(SiteContentItem Item, DateOnly Day, bool IsDue, bool Continues);

public static class CalendarView
{
	// List shows four weeks from the chosen day; ‹ › move by the same.
	public const int ListDays = 28;

	public static CalendarMode ParseMode(string? value) => value?.Trim().ToLowerInvariant() switch
	{
		"week" => CalendarMode.Week,
		"month" => CalendarMode.Month,
		_ => CalendarMode.List,
	};

	public static bool IsMode(string? value) => value?.Trim().ToLowerInvariant() is "list" or "week" or "month";

	public static string Key(CalendarMode mode) => mode.ToString().ToLowerInvariant();

	// A day from the address; anything unreadable or far off (where ‹ › would run off the
	// calendar) is ignored, which means today.
	public static DateOnly? ParseDate(string? value) =>
		DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
		&& d.Year is >= 1900 and <= 2200 ? d : null;

	public static string DateKey(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

	public static bool IsWeekend(DateOnly date) => date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

	// Weeks start on Sunday, as on a US wall calendar and Google's default.
	public static DateOnly WeekStart(DateOnly date) => date.AddDays(-(int)date.DayOfWeek);

	// The days a view covers: Month is whole weeks around the month (the grid), Week is
	// Sunday to Saturday, List is ListDays from the date itself.
	public static (DateOnly From, DateOnly To) Range(CalendarMode mode, DateOnly date)
	{
		switch (mode)
		{
			case CalendarMode.Month:
				var first = new DateOnly(date.Year, date.Month, 1);
				var last = first.AddMonths(1).AddDays(-1);
				return (WeekStart(first), WeekStart(last).AddDays(6));
			case CalendarMode.Week:
				var start = WeekStart(date);
				return (start, start.AddDays(6));
			default:
				return (date, date.AddDays(ListDays - 1));
		}
	}

	public static DateOnly Previous(CalendarMode mode, DateOnly date) => Step(mode, date, -1);
	public static DateOnly Next(CalendarMode mode, DateOnly date) => Step(mode, date, 1);

	private static DateOnly Step(CalendarMode mode, DateOnly date, int by) => mode switch
	{
		CalendarMode.Month => new DateOnly(date.Year, date.Month, 1).AddMonths(by),
		CalendarMode.Week => date.AddDays(7 * by),
		_ => date.AddDays(ListDays * by),
	};

	// The toolbar's range: "December 2026", "Dec 13 – 19, 2026", "Dec 16, 2026 – Jan 12, 2027".
	public static string Label(CalendarMode mode, DateOnly date)
	{
		if (mode == CalendarMode.Month)
			return date.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
		var (from, to) = Range(mode, date);
		return SpanText(from, to);
	}

	public static string SpanText(DateOnly from, DateOnly to)
	{
		var c = CultureInfo.InvariantCulture;
		if (from.Year != to.Year)
			return $"{from.ToString("MMM d, yyyy", c)} – {to.ToString("MMM d, yyyy", c)}";
		if (from.Month != to.Month)
			return $"{from.ToString("MMM d", c)} – {to.ToString("MMM d, yyyy", c)}";
		return $"{from.ToString("MMM d", c)} – {to.Day}, {to.Year}";
	}

	// The day an item starts and ends on the calendar: an event from its start to its end
	// (or its one day), a to-do on its due date (EndDate, else StartDate). Null when it has
	// no date or isn't a calendar kind.
	public static (DateOnly First, DateOnly Last, bool IsDue)? Span(SiteContentItem item)
	{
		switch (item.Kind)
		{
			case ContentKind.Event when item.StartDate is { } start:
				var end = item.EndDate is { } e && e > start ? e : start;
				return (start, end, false);
			case ContentKind.ActionNeeded when (item.EndDate ?? item.StartDate) is { } due:
				return (due, due, true);
			default:
				return null;
		}
	}

	// Every item placed on each day of from..to it falls on, each day's to-dos first, then
	// all-day and multi-day events, then by start time and title.
	public static List<CalendarEntry> Place(IEnumerable<SiteContentItem> items, DateOnly from, DateOnly to)
	{
		var entries = new List<CalendarEntry>();
		foreach (var item in items)
		{
			if (Span(item) is not var (first, last, isDue))
				continue;
			var day = first < from ? from : first;
			var end = last > to ? to : last;
			for (; day <= end; day = day.AddDays(1))
				entries.Add(new CalendarEntry(item, day, isDue, Continues: day > first));
		}
		return entries
			.OrderBy(e => e.Day)
			.ThenBy(e => e.IsDue ? 0 : e.Item.StartTime is null || e.Continues ? 1 : 2)
			.ThenBy(e => e.Item.StartTime ?? TimeOnly.MinValue)
			.ThenBy(e => e.Item.Title, StringComparer.OrdinalIgnoreCase)
			.ToList();
	}

	// "Due", "All day", "6:00 PM", "6:00 – 8:00 PM", or "Continues" on a multi-day event's later days.
	public static string TimeText(CalendarEntry entry)
	{
		if (entry.IsDue)
			return "Due";
		if (entry.Continues)
			return "Continues";
		var item = entry.Item;
		if (item.StartTime is not { } start)
			return "All day";
		var c = CultureInfo.InvariantCulture;
		if (item.EndTime is { } end && end > start && (item.EndDate is null || item.EndDate == item.StartDate))
			return start.ToString("tt", c) == end.ToString("tt", c)
				? $"{start.ToString("h:mm", c)} – {end.ToString("h:mm tt", c)}"
				: $"{start.ToString("h:mm tt", c)} – {end.ToString("h:mm tt", c)}";
		return start.ToString("h:mm tt", c);
	}

	// When an item happens, in full, for its pop-up: "Thursday, December 17 · 6:00 – 8:00 PM",
	// "Dec 14 – 18", "Due Friday, December 18".
	public static string WhenText(SiteContentItem item)
	{
		var c = CultureInfo.InvariantCulture;
		if (Span(item) is not var (first, last, isDue))
			return string.Empty;
		if (isDue)
			return $"Due {first.ToString("dddd, MMMM d", c)}";
		var text = first == last
			? first.ToString("dddd, MMMM d", c)
			: SpanText(first, last);
		var time = TimeText(new CalendarEntry(item, first, false, false));
		return time == "All day" ? text : $"{text} · {time}";
	}

	// Runs of days off with the same note ("Winter Break"), for List: the first day of each
	// run and its last day, weekends between them skipped. Days off without a note are left
	// out (an ordinary weekday off is shown in the grid views only).
	public static List<(DateOnly First, DateOnly Last, string Note)> DaysOffRuns(
		IEnumerable<ReviewDay> days, DateOnly from, DateOnly to)
	{
		var off = days.Where(d => d.Closed && !string.IsNullOrWhiteSpace(d.Note))
			.OrderBy(d => d.Date)
			.ToList();
		var runs = new List<(DateOnly First, DateOnly Last, string Note)>();
		foreach (var day in off)
		{
			var note = day.Note!.Trim();
			if (runs.Count > 0 && runs[^1].Note == note && NextWeekday(runs[^1].Last) == day.Date)
				runs[^1] = (runs[^1].First, day.Date, note);
			else
				runs.Add((day.Date, day.Date, note));
		}
		return runs.Where(r => r.Last >= from && r.First <= to).ToList();
	}

	private static DateOnly NextWeekday(DateOnly date)
	{
		var next = date.AddDays(1);
		while (IsWeekend(next))
			next = next.AddDays(1);
		return next;
	}
}
