using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Enums;
using SiteEngine.Tools;

namespace WebApp.Services;

// IToolAccess for tool pages: the current site's Organization, whether the
// tool (and every tool it requires) is on for it, and which of the tool's
// permission keys this person holds (their role in the Organization, via
// SiteRoleResolver, against each key's MinimumRole), plus any keys their
// roles list as actions (md/Roles.md).
public sealed class ToolAccess(
	ToolRegistry registry,
	SiteContext siteContext,
	SiteRoleResolver roles,
	IDbContextFactory<AppDbContext> dbFactory,
	AuthenticationStateProvider auth,
	NavigationManager navigation,
	IHttpContextAccessor http) : IToolAccess
{
	public async Task<ToolAccessResult> ForCurrentSiteAsync(string toolName, CancellationToken cancellationToken = default)
	{
		var tool = registry.Find(toolName);
		if (tool is null)
			return ToolAccessResult.None;

		await siteContext.InitializeAsync(CurrentHost());
		var site = siteContext.CurrentSite;
		if (site is null)
			return ToolAccessResult.None;

		await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
		var org = await db.Organizations.AsNoTracking()
			.Where(o => o.SiteId == site.Id && o.RetiredAtUtc == null)
			.Select(o => new { o.Id, o.Name })
			.FirstOrDefaultAsync(cancellationToken);
		if (org is null)
			return ToolAccessResult.None;

		var needed = tool.Manifest.Requires.Append(tool.Name).ToList();
		var enabledCount = await db.OrganizationTools
			.CountAsync(t => t.OrganizationId == org.Id && t.Enabled && needed.Contains(t.ToolName), cancellationToken);
		// A core part (the Website) is on wherever the group has its site.
		var enabled = tool.Manifest.IsCore || enabledCount == needed.Count;

		var user = (await auth.GetAuthenticationStateAsync()).User;
		var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
		var signedIn = !string.IsNullOrEmpty(userId);
		var role = signedIn ? await roles.ResolveForOrganizationAsync(userId!, org.Id, cancellationToken) : SiteRole.Viewer;

		// The keys the person's level brings, plus the tool's keys their
		// roles name (md/Roles.md).
		var permissions = ToolAccessResult.PermissionsFor(tool.Manifest, signedIn, role).ToHashSet(StringComparer.Ordinal);
		if (signedIn)
		{
			var toolKeys = tool.Manifest.Permissions.Select(p => p.Key).ToHashSet(StringComparer.Ordinal);
			permissions.UnionWith((await roles.ActionsInOrganizationAsync(userId!, org.Id, cancellationToken)).Where(toolKeys.Contains));
		}

		return new ToolAccessResult(org.Id, org.Name, enabled, signedIn, role, permissions);
	}

	// In a Blazor circuit the page's address; in a plain HTTP request its host.
	private string CurrentHost()
	{
		try
		{
			return new Uri(navigation.Uri).Host;
		}
		catch (InvalidOperationException)
		{
			return http.HttpContext?.Request.Host.Host ?? string.Empty;
		}
	}
}
