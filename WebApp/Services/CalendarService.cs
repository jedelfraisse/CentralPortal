using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Entities;

namespace WebApp.Services;

// A calendar as a site shows it: one of its own (From null), or one a parent
// group shares (From = that group's website name).
public sealed record ShownCalendar(SiteCalendar Calendar, string? From)
{
	public Guid Id => Calendar.Id;
	public bool IsOwn => From is null;
}

// A calendar a parent group shares, for a child site's "Show on our calendar".
public sealed record SharedCalendarChoice(SiteCalendar Calendar, string From, bool Shown);

public sealed record CalendarEdit(Guid? Id, string Name, bool TitlesOnly, bool SharedWithChildren);

public sealed record CalendarResult(bool Success, string? Error, SiteCalendar? Calendar = null);

// A group's calendars (SiteCalendar; md/LaunchFocus.md, "The Calendar"):
// its own, which it adds, renames, shares and deletes on Site admin → Menu &
// pages → Calendar → Calendars, and the ones its parent groups share, which
// it shows or hides. Sharing is a whole calendar, never a date at a time,
// and nothing is copied: a parent's correction shows everywhere at once.
// Who may do this is the calling page's job (the Website's EditSchedule);
// this service only keeps each site to its own calendars.
public sealed class CalendarService(IDbContextFactory<AppDbContext> dbFactory)
{
	public const int MaxNameLength = 60;

	// The site's own calendars, in order. A site with none gets its first,
	// named for its type ("PTA Calendar").
	public async Task<List<SiteCalendar>> ListOwnAsync(Guid siteId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		await EnsureFirstAsync(db, siteId, ct);
		return await OwnQuery(db, siteId).AsNoTracking().ToListAsync(ct);
	}

	// What the site's Calendar page and home page show: its own calendars,
	// then each parent's shared ones it hasn't turned off, nearest parent first.
	public async Task<List<ShownCalendar>> ShownOnAsync(Guid siteId, CancellationToken ct = default)
	{
		var own = await ListOwnAsync(siteId, ct);
		var shared = await SharedWithAsync(siteId, ct);
		return [.. own.Select(c => new ShownCalendar(c, null)), .. shared.Where(s => s.Shown).Select(s => new ShownCalendar(s.Calendar, s.From))];
	}

	// Every calendar the site's parent groups share with it (any depth, like
	// SiteAncestry), and whether it shows them.
	public async Task<List<SharedCalendarChoice>> SharedWithAsync(Guid siteId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var site = await db.Sites.AsNoTracking().FirstOrDefaultAsync(s => s.Id == siteId, ct);
		if (site is null)
			return [];
		await SiteAncestry.LoadAncestorSitesAsync(db, site, ct);
		if (site.AncestorSites.Count == 0)
			return [];

		var ancestorIds = site.AncestorSites.Select(a => a.Id).ToList();
		var calendars = await db.SiteCalendars.AsNoTracking()
			.Where(c => ancestorIds.Contains(c.SiteId) && c.SharedWithChildren)
			.ToListAsync(ct);
		var hidden = await db.HiddenSharedCalendars.Where(h => h.SiteId == siteId).Select(h => h.CalendarId).ToListAsync(ct);

		return calendars
			.OrderBy(c => ancestorIds.IndexOf(c.SiteId))
			.ThenBy(c => c.SortOrder).ThenBy(c => c.Name)
			.Select(c => new SharedCalendarChoice(c, site.AncestorSites.First(a => a.Id == c.SiteId).SiteName, !hidden.Contains(c.Id)))
			.ToList();
	}

	// "Show on our calendar" for a calendar a parent shares.
	public async Task<bool> SetShownAsync(Guid siteId, Guid calendarId, bool shown, CancellationToken ct = default)
	{
		if (!(await SharedWithAsync(siteId, ct)).Any(s => s.Calendar.Id == calendarId))
			return false;
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var row = await db.HiddenSharedCalendars.FirstOrDefaultAsync(h => h.SiteId == siteId && h.CalendarId == calendarId, ct);
		if (shown && row is not null)
			db.HiddenSharedCalendars.Remove(row);
		else if (!shown && row is null)
			db.HiddenSharedCalendars.Add(new HiddenSharedCalendar { SiteId = siteId, CalendarId = calendarId });
		await db.SaveChangesAsync(ct);
		return true;
	}

	// How many dates each of the site's calendars holds: posted dates and days.
	public async Task<Dictionary<Guid, int>> CountsAsync(Guid siteId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var first = await EnsureFirstAsync(db, siteId, ct);
		var items = await db.SiteContentItems
			.Where(i => i.SiteId == siteId && (i.Kind == SiteEngine.Enums.ContentKind.Event || i.Kind == SiteEngine.Enums.ContentKind.ActionNeeded))
			.GroupBy(i => i.CalendarId)
			.Select(g => new { g.Key, Count = g.Count() })
			.ToListAsync(ct);
		var days = await db.ScheduleDays.Where(d => d.SiteId == siteId)
			.GroupBy(d => d.CalendarId)
			.Select(g => new { g.Key, Count = g.Count() })
			.ToListAsync(ct);

		var counts = new Dictionary<Guid, int>();
		foreach (var i in items)
		{
			var id = i.Key ?? first.Id;
			counts[id] = counts.GetValueOrDefault(id) + i.Count;
		}
		foreach (var d in days)
			counts[d.Key] = counts.GetValueOrDefault(d.Key) + d.Count;
		return counts;
	}

	public async Task<CalendarResult> SaveAsync(Guid siteId, CalendarEdit edit, CancellationToken ct = default)
	{
		var name = edit.Name?.Trim() ?? string.Empty;
		if (name.Length == 0)
			return new(false, "Please give the calendar a name.");
		if (name.Length > MaxNameLength)
			return new(false, $"A calendar's name can be at most {MaxNameLength} characters.");

		await using var db = await dbFactory.CreateDbContextAsync(ct);
		await EnsureFirstAsync(db, siteId, ct);
		var own = await OwnQuery(db, siteId).ToListAsync(ct);
		if (own.Any(c => c.Id != edit.Id && string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
			return new(false, $"There's already a calendar called {name}.");

		SiteCalendar calendar;
		if (edit.Id is { } id)
		{
			if (own.FirstOrDefault(c => c.Id == id) is not { } existing)
				return new(false, "That calendar no longer exists.");
			calendar = existing;
		}
		else
		{
			calendar = new SiteCalendar { SiteId = siteId, SortOrder = own.Select(c => c.SortOrder).DefaultIfEmpty(-1).Max() + 1 };
			db.SiteCalendars.Add(calendar);
		}
		calendar.Name = name;
		calendar.TitlesOnly = edit.TitlesOnly;
		calendar.SharedWithChildren = edit.SharedWithChildren;
		await db.SaveChangesAsync(ct);
		return new(true, null, calendar);
	}

	// Deletes one of the site's calendars and every date on it. A site keeps
	// at least one.
	public async Task<CalendarResult> DeleteAsync(Guid siteId, Guid calendarId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var own = await OwnQuery(db, siteId).ToListAsync(ct);
		var calendar = own.FirstOrDefault(c => c.Id == calendarId);
		if (calendar is null)
			return new(false, "That calendar no longer exists.");
		if (own.Count == 1)
			return new(false, "A website keeps at least one calendar.");

		var first = own[0].Id == calendarId ? own[1] : own[0];
		await db.HiddenSharedCalendars.Where(h => h.CalendarId == calendarId).ExecuteDeleteAsync(ct);
		await db.SiteContentItems.Where(i => i.SiteId == siteId && i.CalendarId == calendarId).ExecuteDeleteAsync(ct);
		// Dated items with no calendar count as on the first, so they go with it.
		if (own[0].Id == calendarId)
			await db.SiteContentItems.Where(i => i.SiteId == siteId && i.CalendarId == null
				&& (i.Kind == SiteEngine.Enums.ContentKind.Event || i.Kind == SiteEngine.Enums.ContentKind.ActionNeeded)).ExecuteDeleteAsync(ct);
		await db.ScheduleDays.Where(d => d.CalendarId == calendarId).ExecuteDeleteAsync(ct);
		db.SiteCalendars.Remove(calendar);
		await db.SaveChangesAsync(ct);
		return new(true, null, first);
	}

	private static IQueryable<SiteCalendar> OwnQuery(AppDbContext db, Guid siteId) =>
		db.SiteCalendars.Where(c => c.SiteId == siteId).OrderBy(c => c.SortOrder).ThenBy(c => c.Name);

	// The site's first calendar, made when it has none: named for its
	// Organization Type ("PTA Calendar"), else "Our calendar".
	internal static async Task<SiteCalendar> EnsureFirstAsync(AppDbContext db, Guid siteId, CancellationToken ct)
	{
		if (await OwnQuery(db, siteId).FirstOrDefaultAsync(ct) is { } first)
			return first;
		var typeName = await db.Organizations.Where(o => o.SiteId == siteId).Select(o => o.OrganizationType.Name).FirstOrDefaultAsync(ct);
		var calendar = new SiteCalendar { SiteId = siteId, Name = FirstName(typeName) };
		db.SiteCalendars.Add(calendar);
		await db.SaveChangesAsync(ct);
		return calendar;
	}

	public static string FirstName(string? typeName)
	{
		if (string.IsNullOrWhiteSpace(typeName))
			return "Our calendar";
		var name = $"{typeName.Trim()} Calendar";
		return name.Length <= MaxNameLength ? name : "Our calendar";
	}

	// Is this calendar one of the site's own?
	internal static Task<bool> OwnsAsync(AppDbContext db, Guid siteId, Guid calendarId, CancellationToken ct) =>
		db.SiteCalendars.AnyAsync(c => c.Id == calendarId && c.SiteId == siteId, ct);
}
