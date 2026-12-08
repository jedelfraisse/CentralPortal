using Microsoft.EntityFrameworkCore;
using SiteEngine.Entities;

namespace SiteEngine.Data;

// A site's parent is its Organization's parent's site, at any depth: there
// is no Site.ParentSiteId. This walks up the Organization chain and collects
// each ancestor that has a website, nearest first, into Site.AncestorSites
// (used for theme inheritance, SiteTheme.cs). Ancestors without a website
// are skipped, not a stop: a school under a council with no site still
// inherits from the state's site.
public static class SiteAncestry
{
	// Guards against a bad parent loop in the data.
	private const int MaxDepth = 20;

	public static async Task LoadAncestorSitesAsync(AppDbContext db, Site site, CancellationToken cancellationToken = default)
	{
		site.AncestorSites = [];

		var parentId = await db.Organizations
			.Where(o => o.SiteId == site.Id)
			.Select(o => o.ParentOrganizationId)
			.FirstOrDefaultAsync(cancellationToken);

		var seen = new HashSet<Guid>();
		for (var depth = 0; parentId is { } id && depth < MaxDepth && seen.Add(id); depth++)
		{
			var parent = await db.Organizations
				.Where(o => o.Id == id)
				.Select(o => new { o.ParentOrganizationId, o.Site })
				.FirstOrDefaultAsync(cancellationToken);
			if (parent is null)
				break;
			if (parent.Site is not null)
				site.AncestorSites.Add(parent.Site);
			parentId = parent.ParentOrganizationId;
		}
	}
}
