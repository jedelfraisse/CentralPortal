using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Entities;

namespace WebApp.Services;

public record TypeHomeBoxEdit
{
	public Guid? Id { get; init; }
	public string Title { get; init; } = string.Empty;
	public string? Hint { get; init; }
	public string? Example { get; init; }
	public int SortOrder { get; init; }
}

public record TypeHomeBoxView(TypeHomeBox Box, int UsedBy);

// The home page boxes an Organization Type suggests to its groups
// (TypeHomeBox), edited on Global Admin → Organization Types → Home boxes.
// A box's Key comes from its first title and never changes, so groups that
// made it keep matching it (SitePage.Key) and Copy from live finds it.
public class TypeHomeBoxService(IDbContextFactory<AppDbContext> dbFactory)
{
	public async Task<List<TypeHomeBoxView>> ListAsync(int organizationTypeId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var boxes = await db.TypeHomeBoxes.AsNoTracking()
			.Where(b => b.OrganizationTypeId == organizationTypeId)
			.OrderBy(b => b.SortOrder).ThenBy(b => b.Title)
			.ToListAsync(ct);
		var keys = boxes.Select(b => b.Key).ToList();
		var sites = db.Organizations.Where(o => o.OrganizationTypeId == organizationTypeId && o.SiteId != null).Select(o => o.SiteId);
		var used = await db.SitePages
			.Where(p => p.Key != null && keys.Contains(p.Key) && sites.Contains(p.SiteId))
			.GroupBy(p => p.Key!)
			.Select(g => new { g.Key, Count = g.Count() })
			.ToDictionaryAsync(x => x.Key, x => x.Count, ct);
		return boxes.Select(b => new TypeHomeBoxView(b, used.GetValueOrDefault(b.Key))).ToList();
	}

	public static string? Validate(TypeHomeBoxEdit edit)
	{
		if (string.IsNullOrWhiteSpace(edit.Title))
			return "Please enter the box's title.";
		if (edit.Title.Trim().Length > 100)
			return "The title must be 100 characters or fewer.";
		if (OrganizationType.KeyFrom(edit.Title).Length == 0)
			return "The title needs at least one letter or digit.";
		if (edit.Hint?.Trim().Length > 300)
			return "The hint must be 300 characters or fewer.";
		if (edit.Example?.Trim().Length > 2000)
			return "The example must be 2,000 characters or fewer.";
		return null;
	}

	public async Task<string?> SaveAsync(int organizationTypeId, TypeHomeBoxEdit edit, CancellationToken ct = default)
	{
		if (Validate(edit) is { } error)
			return error;

		await using var db = await dbFactory.CreateDbContextAsync(ct);
		TypeHomeBox box;
		if (edit.Id is Guid id)
		{
			var existing = await db.TypeHomeBoxes.FirstOrDefaultAsync(b => b.Id == id && b.OrganizationTypeId == organizationTypeId, ct);
			if (existing is null)
				return "That box no longer exists.";
			box = existing;
		}
		else
		{
			var key = OrganizationType.KeyFrom(edit.Title);
			if (key.Length > 100)
				key = key[..100];
			if (await db.TypeHomeBoxes.AnyAsync(b => b.OrganizationTypeId == organizationTypeId && b.Key == key, ct))
				return "This type already suggests a box with that title.";
			box = new TypeHomeBox { OrganizationTypeId = organizationTypeId, Key = key };
			db.TypeHomeBoxes.Add(box);
		}

		box.Title = edit.Title.Trim();
		box.Hint = string.IsNullOrWhiteSpace(edit.Hint) ? null : edit.Hint.Trim();
		box.Example = string.IsNullOrWhiteSpace(edit.Example) ? null : edit.Example.Trim();
		box.SortOrder = edit.SortOrder;
		box.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(ct);
		return null;
	}

	// Groups' boxes made from it stay: they're the groups' own now.
	public async Task DeleteAsync(int organizationTypeId, Guid id, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		await db.TypeHomeBoxes.Where(b => b.Id == id && b.OrganizationTypeId == organizationTypeId).ExecuteDeleteAsync(ct);
	}
}
