using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Entities;

namespace WebApp.Services;

// A day on the review screen: what will be saved, and why to look at it.
public sealed record ReviewDay(DateOnly Date, string? Label, bool Closed, string? Note, string? Flag = null);

// Today on the website: "Wednesday, December 16 · A day", "Game 2", or "No
// school today: Winter Break" ("Day off" on a schedule that isn't a school's
// rotation). Null when the schedule doesn't cover today (a weekend, the
// summer, or no schedule yet).
public sealed record TodayOnSchedule(DateOnly Date, string? Label, bool Closed, string? Note, bool Rotation = true)
{
	public string Text => Closed
		? $"{(Rotation ? "No school today" : "Day off")}{(Note is { Length: > 0 } n ? $": {n}" : "")}"
		: Label is { } l ? (l.Length <= 2 ? $"{l} day" : l) : Note ?? "On the schedule";
}

// A calendar's days: a school's A/B days, a league's game days, and days
// off (ScheduleDay, on one of the site's calendars; Site admin → Menu &
// pages → Calendar → Calendars → Days). Putting the two PDFs together and
// checking them is plain logic (Combine, Recount), tested on its own; the
// rest reads and saves. Writes take the site too, and touch only its own
// calendars.
public sealed class ScheduleService(IDbContextFactory<AppDbContext> dbFactory)
{
	public async Task<List<ScheduleDay>> ListAsync(Guid calendarId, CancellationToken ct = default) =>
		await ListAsync([calendarId], ct);

	public async Task<List<ScheduleDay>> ListAsync(IReadOnlyCollection<Guid> calendarIds, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		return await db.ScheduleDays.AsNoTracking().Where(d => calendarIds.Contains(d.CalendarId)).OrderBy(d => d.Date).ToListAsync(ct);
	}

	// Today on the first of these calendars (in the order given: the site's
	// own, then its parents' shared ones) that has a day for it.
	public async Task<TodayOnSchedule?> TodayAsync(IReadOnlyList<Guid> calendarIds, CancellationToken ct = default)
	{
		var today = SchoolClock.Today();
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var days = await db.ScheduleDays.AsNoTracking().Where(d => calendarIds.Contains(d.CalendarId) && d.Date == today).ToListAsync(ct);
		var day = calendarIds.Select(id => days.FirstOrDefault(d => d.CalendarId == id)).FirstOrDefault(d => d is not null);
		if (day is null)
			return null;
		var rotation = !await db.ScheduleDays.AnyAsync(d => d.CalendarId == day.CalendarId && d.Label != null && d.Label.Length > 2, ct);
		return new TodayOnSchedule(day.Date, day.Label, day.Closed, day.Note, rotation);
	}

	// Saves a reviewed calendar: it replaces every day from its first to its
	// last (a new school year leaves last year's alone).
	public async Task ReplaceAsync(Guid siteId, Guid calendarId, IReadOnlyList<ReviewDay> days, CancellationToken ct = default)
	{
		if (days.Count == 0)
			return;
		var from = days.Min(d => d.Date);
		var to = days.Max(d => d.Date);

		await using var db = await dbFactory.CreateDbContextAsync(ct);
		if (!await CalendarService.OwnsAsync(db, siteId, calendarId, ct))
			return;
		await db.ScheduleDays.Where(d => d.CalendarId == calendarId && d.Date >= from && d.Date <= to).ExecuteDeleteAsync(ct);
		db.ScheduleDays.AddRange(days.Where(d => !IsWeekend(d.Date)).Select(d => new ScheduleDay
		{
			SiteId = siteId,
			CalendarId = calendarId,
			Date = d.Date,
			Label = d.Closed ? null : CleanLabel(d.Label),
			Closed = d.Closed,
			Note = Clean(d.Note),
		}));
		await db.SaveChangesAsync(ct);
	}

	// Changes one day. With recount, the school days after it take the
	// letters in turn again: a snow day closes Thursday, and Friday becomes
	// what Thursday was.
	public async Task SaveDayAsync(Guid siteId, Guid calendarId, DateOnly date, string? label, bool closed, string? note, bool recount, CancellationToken ct = default)
	{
		if (IsWeekend(date))
			return;
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		if (!await CalendarService.OwnsAsync(db, siteId, calendarId, ct))
			return;
		var days = await db.ScheduleDays.Where(d => d.CalendarId == calendarId).OrderBy(d => d.Date).ToListAsync(ct);
		var rotation = Rotation(days.Select(d => d.Label));

		var day = days.FirstOrDefault(d => d.Date == date);
		if (day is null)
		{
			day = new ScheduleDay { SiteId = siteId, CalendarId = calendarId, Date = date };
			db.ScheduleDays.Add(day);
			days.Add(day);
			days.Sort((a, b) => a.Date.CompareTo(b.Date));
		}
		day.Closed = closed;
		day.Label = closed ? null : CleanLabel(label);
		day.Note = Clean(note);

		if (recount && rotation.Count > 0 && IsRotation(days.Select(d => d.Label)))
		{
			var letters = Recount(days.Select(d => new ReviewDay(d.Date, d.Label, d.Closed, d.Note)).ToList(), date, rotation);
			foreach (var d in days)
				d.Label = letters[d.Date];
		}
		await db.SaveChangesAsync(ct);
	}

	// Deletes every day of the calendar from one date to another.
	public async Task ClearAsync(Guid siteId, Guid calendarId, DateOnly from, DateOnly to, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		await db.ScheduleDays.Where(d => d.SiteId == siteId && d.CalendarId == calendarId && d.Date >= from && d.Date <= to).ExecuteDeleteAsync(ct);
	}

	// ---------------- Putting the files together ----------------

	// The A/B calendar's days, checked against the district's days off when
	// there is one. Flags say what to look at; nothing is changed silently
	// except filling in a day off the A/B calendar left blank.
	public static List<ReviewDay> Combine(DayCalendarRead? letters, DayCalendarRead? district)
	{
		var days = new SortedDictionary<DateOnly, ReviewDay>();
		foreach (var d in letters?.Days ?? [])
			if (!IsWeekend(d.Date))
				days[d.Date] = new ReviewDay(d.Date, d.Label, d.Closed, d.Note);

		var hasLetters = days.Values.Any(d => d.Label is not null);
		if (hasLetters)
			TrimSummer(days);
		var firstLetter = hasLetters ? days.Values.First(d => d.Label is not null).Date : DateOnly.MinValue;
		var lastLetter = hasLetters ? days.Values.Last(d => d.Label is not null).Date : DateOnly.MaxValue;
		bool InSchoolYear(DateOnly date) => date >= firstLetter && date <= lastLetter;

		if (district is not null)
		{
			var closed = district.Days.ToDictionary(d => d.Date);
			foreach (var off in district.Days.Where(d => !IsWeekend(d.Date)))
			{
				if (!days.TryGetValue(off.Date, out var day))
					days[off.Date] = new ReviewDay(off.Date, null, true, off.Note, hasLetters ? "Only on the district calendar." : null);
				else if (day.Label is not null)
					days[off.Date] = day with { Flag = $"The district calendar says no school ({off.Note}), but this has a {day.Label}." };
				else if (string.IsNullOrWhiteSpace(day.Note))
					days[off.Date] = day with { Note = off.Note };
			}
			if (hasLetters)
				foreach (var day in days.Values.Where(d => d.Closed && d.Flag is null && !closed.ContainsKey(d.Date) && InSchoolYear(d.Date)).ToList())
					days[day.Date] = day with { Flag = "No letter, but the district calendar has school this day." };

			var lettered = days.Values.Where(d => d.Label is not null).ToList();
			if (hasLetters && district.FirstDay is { } first && lettered[0].Date != first)
				days[lettered[0].Date] = days[lettered[0].Date] with { Flag = $"The district's first day of school is {first:MMMM d}." };
			if (hasLetters && district.LastDay is { } last && lettered[^1].Date != last)
				days[lettered[^1].Date] = days[lettered[^1].Date] with { Flag = $"The district's last day of school is {last:MMMM d}." };
		}

		// The letters go in turn over school days, across breaks.
		var rotation = Rotation(days.Values.Select(d => d.Label));
		string? previous = null;
		foreach (var day in days.Values.Where(d => !d.Closed).ToList())
		{
			if (day.Label is null)
			{
				if (hasLetters && day.Flag is null)
					days[day.Date] = day with { Flag = "A school day with no letter." };
				continue;
			}
			if (previous is not null && rotation.Count > 1 && day.Flag is null)
			{
				var expected = rotation[(rotation.IndexOf(previous) + 1) % rotation.Count];
				if (day.Label != expected)
					days[day.Date] = day with { Flag = $"After {previous} comes {expected}, but this has {day.Label}." };
			}
			previous = day.Label;
		}

		return days.Values.ToList();
	}

	// Weekdays before the first lettered day and after the last are summer:
	// dropped unless the calendar says something about them (a Flex Day).
	private static void TrimSummer(SortedDictionary<DateOnly, ReviewDay> days)
	{
		var first = days.Values.First(d => d.Label is not null).Date;
		var last = days.Values.Last(d => d.Label is not null).Date;
		foreach (var day in days.Values.Where(d => (d.Date < first || d.Date > last) && d.Closed && string.IsNullOrWhiteSpace(d.Note)).ToList())
			days.Remove(day.Date);
	}

	// A school's rotation: day labels of one or two characters (A and B, or
	// 1 to 6) that take turns. "Game 1" isn't one, and nothing moves along.
	public static bool IsRotation(IEnumerable<string?> labels)
	{
		var all = labels.OfType<string>().ToList();
		return all.Count > 0 && all.All(l => l.Length <= 2);
	}

	// The letters a school goes through, in order: A, B (or 1 to 6).
	public static List<string> Rotation(IEnumerable<string?> letters) =>
		letters.OfType<string>().Distinct().OrderBy(l => l, StringComparer.Ordinal).ToList();

	// Each day's letter once the school days from `from` on take their turns
	// again: after the day itself if it has a letter, else after the last
	// lettered school day before it.
	public static Dictionary<DateOnly, string?> Recount(IReadOnlyList<ReviewDay> days, DateOnly from, IReadOnlyList<string> rotation)
	{
		var result = days.ToDictionary(d => d.Date, d => d.Closed ? null : d.Label);
		if (rotation.Count == 0)
			return result;

		var ordered = days.OrderBy(d => d.Date).ToList();
		var anchor = ordered.LastOrDefault(d => d.Date <= from && !d.Closed && d.Label is not null && rotation.Contains(d.Label));
		var next = anchor is null ? 0 : (rotation.ToList().IndexOf(anchor.Label!) + 1) % rotation.Count;
		foreach (var day in ordered.Where(d => d.Date > (anchor?.Date ?? DateOnly.MinValue) && d.Date >= from && !d.Closed))
		{
			result[day.Date] = rotation[next];
			next = (next + 1) % rotation.Count;
		}
		return result;
	}

	public static bool IsWeekend(DateOnly date) => date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

	private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

	// "a" -> "A"; "Game 1" stays as typed.
	public static string? CleanLabel(string? label) =>
		Clean(label) is { } l ? (l.Length <= 2 ? l.ToUpperInvariant() : l) : null;
}
