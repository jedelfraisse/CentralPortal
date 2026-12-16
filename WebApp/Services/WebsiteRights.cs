using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using SiteEngine.Entities;
using SiteEngine.Enums;
using SiteEngine.Tools;

namespace WebApp.Services;

// What one person may change on a group's website menu and pages, from the
// Website's actions (md/Roles.md) and each section's "Roles that can edit" roles:
//   EditMenu      - add, rename, hide and order sections
//   EditPages     - every page of every section
//   EditHomeBoxes - the home page's boxes
//   EditSchedule  - the Calendar's schedule (A/B days, game days)
// and a section's own editor roles - that section's pages only.
// Code checks these, never a role by name.
public sealed record WebsiteRights(Guid? OrganizationId, bool EditMenu, bool EditAllPages, bool EditHomeBoxes, IReadOnlySet<Guid> RoleIds, bool EditSchedule = false)
{
	public static readonly WebsiteRights None = new(null, false, false, false, new HashSet<Guid>());

	// May they add, change and delete this section's pages (or, for the
	// Home section, its boxes)?
	public bool CanEditPagesIn(SiteSection section) => section.Kind switch
	{
		SectionKind.Home => EditHomeBoxes,
		_ when !SiteMenuService.HoldsPages(section.Kind) => false,
		_ => EditAllPages || section.EditorRoleIds().Overlaps(RoleIds),
	};

	// Anything at all on Site admin's Menu & pages.
	public bool Any(IEnumerable<SiteSection> sections) =>
		EditMenu || EditAllPages || EditHomeBoxes || EditSchedule || sections.Any(CanEditPagesIn);
}

public sealed class WebsiteRightsService(IToolAccess toolAccess, SiteRoleResolver roles, AuthenticationStateProvider auth)
{
	public async Task<WebsiteRights> ForCurrentSiteAsync(CancellationToken ct = default)
	{
		var website = await toolAccess.ForCurrentSiteAsync(WebsiteManifest.Name, ct);
		if (website.OrganizationId is not { } orgId || !website.SignedIn)
			return WebsiteRights.None;

		var userId = (await auth.GetAuthenticationStateAsync()).User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
		var roleIds = string.IsNullOrEmpty(userId)
			? new HashSet<Guid>()
			: await roles.RoleIdsInOrganizationAsync(userId, orgId, ct);

		return new WebsiteRights(orgId,
			website.Has(WebsiteManifest.Keys.EditMenu),
			website.Has(WebsiteManifest.Keys.EditPages),
			website.Has(WebsiteManifest.Keys.EditHomeBoxes),
			roleIds,
			website.Has(WebsiteManifest.Keys.EditSchedule));
	}
}
