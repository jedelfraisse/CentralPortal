using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Entities;
using SiteEngine.Tools;

namespace WebApp.Services;

// Turns tools on and off for an Organization (Global Admin → Organizations →
// Tools tab). Rules: most tools need a website we host; a tool can only go
// on when the tools it requires are on, and a tool can't go off while an
// enabled tool requires it. Turning off keeps the row (and its settings).
public class OrganizationToolService(IDbContextFactory<AppDbContext> dbFactory, ToolRegistry registry)
{
	public sealed record ToolState(RegisteredTool Tool, bool Enabled, string? Blocked);

	public async Task<List<ToolState>> ListAsync(Guid organizationId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var hasSite = await db.Organizations.AnyAsync(o => o.Id == organizationId && o.SiteId != null, ct);
		var on = await EnabledAsync(db, organizationId, ct);

		return registry.Tools
			.Where(t => t.Manifest.Scope == ToolScope.Organization && !t.Manifest.IsCore)
			.Select(t => new ToolState(t, on.Contains(t.Name), BlockedReason(t, on.Contains(t.Name), hasSite, on)))
			.ToList();
	}

	// The visitor buttons of the tools on for the group whose site this is
	// (Shop Queue's "Check in"), primary ones first. None for a site with no
	// Organization.
	public async Task<List<ToolVisitorAction>> VisitorActionsForSiteAsync(Guid siteId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var orgId = await db.Organizations.Where(o => o.SiteId == siteId).Select(o => (Guid?)o.Id).FirstOrDefaultAsync(ct);
		if (orgId is null)
			return [];
		var on = await EnabledAsync(db, orgId.Value, ct);
		return registry.Tools
			.Where(t => on.Contains(t.Name) && t.Manifest.Scope == ToolScope.Organization)
			.SelectMany(t => t.Manifest.VisitorActions)
			.OrderByDescending(a => a.Primary)
			.ToList();
	}

	// Returns why it couldn't be changed, or null when done.
	public async Task<string?> SetEnabledAsync(Guid organizationId, string toolName, bool enabled, CancellationToken ct = default)
	{
		var tool = registry.Find(toolName);
		if (tool is null)
			return "That tool isn't in this version of Central Portal.";
		if (tool.Manifest.IsCore)
			return $"{tool.Manifest.DisplayName} is part of Central Portal, so it's always on.";

		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var org = await db.Organizations.FirstOrDefaultAsync(o => o.Id == organizationId, ct);
		if (org is null)
			return "Organization not found.";

		var on = await EnabledAsync(db, organizationId, ct);
		var blocked = BlockedReason(tool, !enabled, org.SiteId is not null, on);
		if (blocked is not null)
			return blocked;

		var row = await db.OrganizationTools.FirstOrDefaultAsync(t => t.OrganizationId == organizationId && t.ToolName == tool.Name, ct);
		if (row is null)
		{
			if (!enabled)
				return null;
			row = new OrganizationTool { OrganizationId = organizationId, ToolName = tool.Name };
			db.OrganizationTools.Add(row);
		}
		row.Enabled = enabled;
		row.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(ct);
		return null;
	}

	// Why the tool's switch can't move from its current state (isOn), or null.
	private string? BlockedReason(RegisteredTool tool, bool isOn, bool hasSite, HashSet<string> on)
	{
		if (!isOn)
		{
			if (tool.Manifest.RequiresHostedSite && !hasSite)
				return "Needs a website we host. Add one on the Website & branding tab first.";
			var missing = tool.Manifest.Requires.Where(r => !on.Contains(r)).ToList();
			if (missing.Count > 0)
				return $"Turn on {string.Join(" and ", missing.Select(DisplayName))} first.";
			return null;
		}

		var dependents = registry.Tools.Where(t => on.Contains(t.Name) && t.Manifest.Requires.Contains(tool.Name)).ToList();
		return dependents.Count > 0
			? $"{string.Join(" and ", dependents.Select(t => t.Manifest.DisplayName))} needs it. Turn that off first."
			: null;
	}

	private string DisplayName(string toolName) => registry.Find(toolName)?.Manifest.DisplayName ?? toolName;

	private static async Task<HashSet<string>> EnabledAsync(AppDbContext db, Guid organizationId, CancellationToken ct) =>
		(await db.OrganizationTools
			.Where(t => t.OrganizationId == organizationId && t.Enabled)
			.Select(t => t.ToolName)
			.ToListAsync(ct))
		.ToHashSet(StringComparer.OrdinalIgnoreCase);
}
