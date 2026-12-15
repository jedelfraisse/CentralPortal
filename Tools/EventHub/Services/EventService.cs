using System.Globalization;
using System.Text;
using EventHub.Data;
using EventHub.Models;
using Microsoft.EntityFrameworkCore;

namespace EventHub.Services;

// Events of one Organization. Every call takes the OrganizationId the page
// got from IToolAccess, so one group can never read or change another's.
public class EventService(IDbContextFactory<EventHubDbContext> dbFactory)
{
	public async Task<List<Event>> ListAsync(Guid organizationId, bool includeDrafts, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		return await db.Events.AsNoTracking()
			.Include(e => e.Tools)
			.Where(e => e.OrganizationId == organizationId && (includeDrafts || e.Status != EventStatus.Draft))
			.OrderBy(e => e.StartsAt)
			.ToListAsync(ct);
	}

	public async Task<Event?> GetAsync(Guid organizationId, Guid eventId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		return await db.Events.AsNoTracking().Include(e => e.Tools)
			.FirstOrDefaultAsync(e => e.OrganizationId == organizationId && e.Id == eventId, ct);
	}

	public async Task<Event?> GetBySlugAsync(Guid organizationId, string slug, bool includeDrafts, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		return await db.Events.AsNoTracking().Include(e => e.Tools)
			.FirstOrDefaultAsync(e => e.OrganizationId == organizationId && e.Slug == slug
				&& (includeDrafts || e.Status != EventStatus.Draft), ct);
	}

	// Adds a new event (Id not in the database yet) or updates an existing
	// one. Returns an error message, or null when saved. The slug is made
	// from the title and year on create and kept after that, so links stay good.
	public async Task<string?> SaveAsync(Guid organizationId, Event input, CancellationToken ct = default)
	{
		if (string.IsNullOrWhiteSpace(input.Title))
			return "Give the event a title.";
		if (input.EndsAt is { } end && end < input.StartsAt)
			return "The end time is before the start time.";

		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var row = await db.Events.FirstOrDefaultAsync(e => e.Id == input.Id, ct);
		if (row is not null && row.OrganizationId != organizationId)
			return "That event belongs to another group.";

		if (row is null)
		{
			row = new Event { Id = input.Id, OrganizationId = organizationId };
			row.Slug = await UniqueSlugAsync(db, organizationId, $"{input.Title} {input.StartsAt.Year}", ct);
			db.Events.Add(row);
		}

		row.Title = input.Title.Trim();
		row.Summary = Clean(input.Summary);
		row.Description = Clean(input.Description);
		row.Location = Clean(input.Location);
		row.StartsAt = input.StartsAt;
		row.EndsAt = input.EndsAt;
		row.Status = input.Status;
		row.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(ct);
		return null;
	}

	public async Task<bool> DeleteAsync(Guid organizationId, Guid eventId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var row = await db.Events.FirstOrDefaultAsync(e => e.OrganizationId == organizationId && e.Id == eventId, ct);
		if (row is null)
			return false;
		db.Events.Remove(row);
		await db.SaveChangesAsync(ct);
		return true;
	}

	// Adds or removes a tool on an event. Whether the tool is on for the
	// group is the page's check (IToolAccess); this only records the choice.
	public async Task SetToolAsync(Guid organizationId, Guid eventId, string toolName, bool added, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var ev = await db.Events.Include(e => e.Tools)
			.FirstOrDefaultAsync(e => e.OrganizationId == organizationId && e.Id == eventId, ct)
			?? throw new InvalidOperationException("Event not found.");

		var existing = ev.Tools.FirstOrDefault(t => t.ToolName == toolName);
		if (added && existing is null)
			ev.Tools.Add(new EventTool { EventId = ev.Id, ToolName = toolName });
		else if (!added && existing is not null)
			ev.Tools.Remove(existing);
		else
			return;

		ev.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(ct);
	}

	public static string Slugify(string text)
	{
		var normalized = text.Normalize(NormalizationForm.FormD);
		var sb = new StringBuilder();
		var dash = false;
		foreach (var c in normalized)
		{
			if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
				continue;
			if (char.IsAsciiLetterOrDigit(c))
			{
				sb.Append(char.ToLowerInvariant(c));
				dash = false;
			}
			else if (!dash && sb.Length > 0)
			{
				sb.Append('-');
				dash = true;
			}
		}
		var slug = sb.ToString().Trim('-');
		if (slug.Length > 100)
			slug = slug[..100].Trim('-');
		return slug.Length == 0 ? "event" : slug;
	}

	private static async Task<string> UniqueSlugAsync(EventHubDbContext db, Guid organizationId, string text, CancellationToken ct)
	{
		var baseSlug = Slugify(text);
		var slug = baseSlug;
		for (var n = 2; await db.Events.AnyAsync(e => e.OrganizationId == organizationId && e.Slug == slug, ct); n++)
			slug = $"{baseSlug}-{n}";
		return slug;
	}

	private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
