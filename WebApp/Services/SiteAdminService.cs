using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SiteEngine;
using SiteEngine.Data;
using SiteEngine.Entities;
using SiteEngine.Enums;
using SiteEngine.Identity;

namespace WebApp.Services;

public record SiteAdminResult(bool Success, string? Error, Site? Site = null);
public record SiteSummary(int UserCount, int ChildSiteCount);

// Contact/login data for a single site, as shown alongside its computed
// URLs in the Global Admin Sites list and Site Detail.
// ContactAdminName/Email come from whichever current-school-year
// OrganizationRole (in the site's Organization) is flagged IsPrimaryContact — not a separate field on Site, so there's only
// one place a "who do we contact for this site" answer can come from.
// One row of the Sites list (GetSiteListAsync).
// ParentName is the Organization's parent; LevelName the type's word for its
// level ("Council", "School"); ChildSiteCount how many of its child
// Organizations have a website.
public record SiteListItem(
	Site Site, Guid? OrganizationId, string? OrganizationName, bool OrganizationRetired,
	string? ParentName, int ChildSiteCount, string? LevelName = null);
public record SiteActivity(string? ContactAdminName, string? ContactAdminEmail, DateTimeOffset? LastLogin, DateTimeOffset? LastAdminLogin);

// Backs the Site Detail page's Branding edit card. Property-initializer
// record rather than a positional one — it's grown past what's safe to pass
// positionally (27 fields, several same-typed int?s back to back) — see
// SaveBrandingAsync's object-initializer construction. Blank strings are
// normalized to null by UpdateBrandingAsync (an unset color/image falls
// through to the nearest ancestor site or the global default — see
// SiteTheme.cs — rather than pinning an explicit value).
public record BrandingUpdate
{
	public string? BannerUrl { get; init; }
	public string? PrimaryColor { get; init; }
	public string? AccentColor { get; init; }
	public string? TopBarColor { get; init; }
	public string? FooterColor1 { get; init; }
	public string? FooterColor2 { get; init; }
	public string? FooterColor3 { get; init; }
	public string? FooterColor4 { get; init; }
	public string? PTALogoVariantUrl { get; init; }
	public string? DistrictLogoUrl { get; init; }
	public string? SchoolCrestUrl { get; init; }
	public string? PartnerLogoUrl { get; init; }

}

// Admin-editable logo fields; every organization site can have each one.
// Deliberately excludes LogoUrl, which is never hand-uploaded — see
// GeneratePtaLogoAsync/EnsureGeneratedLogoAsync.
public enum SiteLogoField
{
	PTALogoVariant,
	SchoolCrest,
	DistrictLogo,
	PartnerLogo,
}

// Backs the Global Admin "Sites" tab: the flat list of organization sites,
// creation, and Hostname/Domain edits. Read-only site queries that predate this
// (GetSiteStatusAsync/SetSiteStatusAsync) stay on
// DashboardService; this service owns everything new for site administration.
public class SiteAdminService(
	IDbContextFactory<AppDbContext> dbFactory, PtaLogoGenerationService logoGenerator, UserManager<ApplicationUser> userManager)
{
	private readonly IDbContextFactory<AppDbContext> _dbFactory = dbFactory;
	private readonly PtaLogoGenerationService _logoGenerator = logoGenerator;

	public async Task<Site?> GetSiteDetailAsync(Guid id, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var site = await db.Sites.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
		if (site is not null)
			await SiteAncestry.LoadAncestorSitesAsync(db, site, cancellationToken);
		return site;
	}

	// The Sites list: every hosted website (not the Portal), with the
	// Organization it belongs to (CLAUDE.md §1a: every site has one), that
	// Organization's parent and level. A standalone group has no parent.
	public async Task<List<SiteListItem>> GetSiteListAsync(CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		var sites = await db.Sites
			.Where(s => s.SiteType != SiteType.Portal)
			.ToListAsync(cancellationToken);
		var orgs = await db.Organizations
			.Where(o => o.SiteId != null)
			.Select(o => new
			{
				SiteId = o.SiteId!.Value, o.Id, o.Name, o.RetiredAtUtc,
				ParentName = o.ParentOrganization != null ? o.ParentOrganization.Name : null,
				LevelName = o.OrganizationLevel.Name,
				ChildSites = db.Organizations.Count(c => c.ParentOrganizationId == o.Id && c.SiteId != null),
			})
			.ToListAsync(cancellationToken);
		var bySite = orgs.GroupBy(o => o.SiteId).ToDictionary(g => g.Key, g => g.First());

		return sites.Select(s =>
		{
			var org = bySite.GetValueOrDefault(s.Id);
			return new SiteListItem(s, org?.Id, org?.Name, org?.RetiredAtUtc is not null, org?.ParentName,
				org?.ChildSites ?? 0, org?.LevelName);
		}).ToList();
	}

	// For each site: how many communities belong to it (children of its
	// Organization, websites or not). The Sites list shows this beside how
	// many of them have a site of their own.
	public async Task<Dictionary<Guid, int>> GetMemberCountsAsync(CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		return await db.Organizations
			.Where(o => o.ParentOrganization != null && o.ParentOrganization.SiteId != null)
			.GroupBy(o => o.ParentOrganization!.SiteId!.Value)
			.Select(g => new { SiteId = g.Key, Count = g.Count() })
			.ToDictionaryAsync(x => x.SiteId, x => x.Count, cancellationToken);
	}

	// The address to offer for a community's new site: its name
	// ("arrowheadelementarypta") if that's free, else its ID plus its type
	// ("00014553pta"), else the name with a number. TakenFirstChoice is set
	// when the name was taken, so the form can say why it suggests the other.
	public async Task<(string Suggested, string? TakenFirstChoice)> SuggestHostnameAsync(
		string name, string? identifier, string typeName, CancellationToken cancellationToken = default)
	{
		static string Squash(string text) => SlugifyHostname(text).Replace("-", "");

		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		async Task<bool> Free(string host) => host != "" && !await db.Sites.AnyAsync(s => s.Hostname == host, cancellationToken);

		var byName = Squash(name);
		if (await Free(byName))
			return (byName, null);

		var byId = string.IsNullOrWhiteSpace(identifier) ? "" : Squash(identifier) + Squash(typeName);
		if (await Free(byId))
			return (byId, byName == "" ? null : byName);

		for (var i = 2; ; i++)
			if (await Free($"{byName}{i}"))
				return ($"{byName}{i}", byName == "" ? null : byName);
	}

	// Global Admin → Organizations → a community → Website: makes its hosted
	// site and links it in one step. Every Site belongs to exactly one
	// Organization (CLAUDE.md §1a), at any level; whether a level may have a
	// site is OrganizationLevel.IsSiteEligible. The site starts Pending and
	// hidden from search; launching is a separate, deliberate step on the
	// site's own page. Its parent is never stored: it's the parent
	// Organization's site (SiteAncestry). Its PTA ID is the Organization's
	// identifier when that fits, else a generated placeholder.
	public async Task<SiteAdminResult> CreateSiteForOrganizationAsync(
		Guid organizationId, string hostname, CancellationToken cancellationToken = default)
	{
		hostname = hostname.Trim().ToLowerInvariant();
		if (!System.Text.RegularExpressions.Regex.IsMatch(hostname, "^[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?$"))
			return new SiteAdminResult(false, "The address can use letters, numbers and hyphens (not at the start or end).");

		string name;
		string ptaId;
		bool ptaLogo;
		string? layout;
		string? themeKey;
		await using (var db = await _dbFactory.CreateDbContextAsync(cancellationToken))
		{
			var org = await db.Organizations
				.Include(o => o.OrganizationType)
				.Include(o => o.OrganizationLevel)
				.Include(o => o.ParentOrganization)
				.FirstOrDefaultAsync(o => o.Id == organizationId, cancellationToken);
			if (org is null)
				return new SiteAdminResult(false, "Organization not found.");
			if (org.SiteId is not null)
				return new SiteAdminResult(false, "This community already has a website.");
			if (!org.OrganizationLevel.IsSiteEligible)
				return new SiteAdminResult(false, $"{org.OrganizationLevel.Name} communities don't have websites (Organization Types → Levels).");

			name = org.Name;
			// The type's website starter: its logo rule and default look.
			ptaLogo = org.OrganizationType.LogoRule == TypeLogoRule.PtaTemplate;
			layout = org.OrganizationType.StarterLayout == SiteLayouts.Community ? null : org.OrganizationType.StarterLayout;
			// Its default theme, when that's offered and for the starting layout.
			var defaultTheme = org.OrganizationType.DefaultThemeKey;
			themeKey = defaultTheme is null ? null : (await db.Themes.AsNoTracking().FirstOrDefaultAsync(t => t.Key == defaultTheme, cancellationToken)) is { } theme
				&& theme.IsOffered && theme.Layout == org.OrganizationType.StarterLayout ? theme.Key : null;

			var id = org.IdentifierValue?.Trim();
			ptaId = !string.IsNullOrEmpty(id) && id.Length <= 8 && !await db.Sites.AnyAsync(s => s.PtaId == id, cancellationToken)
				? id
				: await UnusedPlaceholderPtaIdAsync(db, cancellationToken);
		}

		var created = await CreateSiteAsync(name, ptaId, hostname, domain: "", SiteStatus.Pending, ptaLogo, cancellationToken);
		if (!created.Success || created.Site is null)
			return created;

		await using (var db = await _dbFactory.CreateDbContextAsync(cancellationToken))
		{
			var org = await db.Organizations.FirstAsync(o => o.Id == organizationId, cancellationToken);
			org.SiteId = created.Site.Id;
			org.UpdatedAtUtc = DateTimeOffset.UtcNow;
			if (layout is not null || themeKey is not null)
			{
				var site = await db.Sites.FirstAsync(s => s.Id == created.Site.Id, cancellationToken);
				site.Layout = created.Site.Layout = layout;
				site.ThemeKey = created.Site.ThemeKey = themeKey;
			}
			await db.SaveChangesAsync(cancellationToken);
		}
		return created;
	}

	// Site.PtaId is required and unique; types without a PTA ID get one of
	// these until PtaId is generalized (CLAUDE.md §0a).
	private static async Task<string> UnusedPlaceholderPtaIdAsync(AppDbContext db, CancellationToken cancellationToken)
	{
		while (true)
		{
			var candidate = "9" + Random.Shared.Next(0, 10_000_000).ToString("D7");
			if (!await db.Sites.AnyAsync(s => s.PtaId == candidate, cancellationToken))
				return candidate;
		}
	}

	private async Task<SiteAdminResult> CreateSiteAsync(
		string siteName, string ptaId, string hostname, string domain, SiteStatus status, bool ptaLogo, CancellationToken cancellationToken)
	{
		siteName = siteName.Trim();
		ptaId = ptaId.Trim();
		hostname = hostname.Trim().ToLowerInvariant();
		domain = domain.Trim().ToLowerInvariant();

		if (string.IsNullOrWhiteSpace(siteName))
			return new SiteAdminResult(false, "Site name is required.");
		if (string.IsNullOrWhiteSpace(ptaId))
			return new SiteAdminResult(false, "PTA ID # is required.");
		if (ptaId.Length > 8)
			return new SiteAdminResult(false, "PTA ID # must be 8 characters or fewer.");
		if (string.IsNullOrWhiteSpace(hostname))
			return new SiteAdminResult(false, "Hostname is required.");

		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		if (await db.Sites.AnyAsync(s => s.PtaId == ptaId, cancellationToken))
			return new SiteAdminResult(false, $"PTA ID \"{ptaId}\" is already in use.");

		if (await db.Sites.AnyAsync(s => s.Hostname == hostname, cancellationToken))
			return new SiteAdminResult(false, $"Hostname \"{hostname}\" is already in use.");

		if (!string.IsNullOrEmpty(domain) && await db.Sites.AnyAsync(s => s.Domain == domain, cancellationToken))
			return new SiteAdminResult(false, $"Domain \"{domain}\" is already in use.");

		var site = new Site
		{
			PtaId = ptaId,
			SiteType = SiteType.Organization,
			SiteName = siteName,
			Hostname = hostname,
			Domain = domain,
			SiteStatus = status,
			CreatedAtUtc = DateTimeOffset.UtcNow,
			UpdatedAtUtc = DateTimeOffset.UtcNow,
		};

		// Generate the masthead logo up front (site.Id is already assigned —
		// Site.Id is a client-generated Guid, not identity/sequence-based) so
		// a brand-new site shows its name-stamped logo immediately in the
		// Sites list, instead of waiting for EnsureGeneratedLogoAsync's lazy
		// first-page-visit fallback.
		// Only PTAs: the template and the fallback badge are both PTA logos.
		if (ptaLogo)
			site.LogoUrl = await GenerateLogoAsync(db, site, cancellationToken);

		db.Sites.Add(site);

		try
		{
			await db.SaveChangesAsync(cancellationToken);
		}
		catch (DbUpdateException)
		{
			return new SiteAdminResult(false, "Could not save the site — its PTA ID, hostname, or domain may already be in use.");
		}

		return new SiteAdminResult(true, null, site);
	}

	public async Task<SiteAdminResult> UpdateSiteStatusAsync(
		Guid siteId, SiteStatus status, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var site = await db.Sites.FirstOrDefaultAsync(s => s.Id == siteId, cancellationToken);
		if (site is null)
			return new SiteAdminResult(false, "Site not found.");

		site.SiteStatus = status;
		site.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(cancellationToken);

		return new SiteAdminResult(true, null, site);
	}

	public async Task<SiteSummary> GetSiteSummaryAsync(Guid siteId, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var userCount = await db.OrganizationRoles
			.Where(r => r.Organization.SiteId == siteId)
			.Select(r => r.PersonId)
			.Distinct()
			.CountAsync(cancellationToken);

		var childSiteCount = await db.Organizations.CountAsync(
			o => o.SiteId != null && o.ParentOrganization != null && o.ParentOrganization.SiteId == siteId, cancellationToken);

		return new SiteSummary(userCount, childSiteCount);
	}

	// Batched so a page rendering a whole list of sites (the Sites tab) issues one round of queries instead of
	// N+1 per row. LastAdminLogin is the most recent LoginHistory row whose
	// user held SiteAdmin+ on that site at all (not scoped to the login's
	// school year — role history isn't tracked at that granularity).
	public async Task<Dictionary<Guid, SiteActivity>> GetSiteActivityAsync(
		IReadOnlyCollection<Guid> siteIds, CancellationToken cancellationToken = default)
	{
		if (siteIds.Count == 0)
			return new Dictionary<Guid, SiteActivity>();

		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		// Primary contacts in each group's counting cycle (RoleTerms).
		var contactRows = await db.OrganizationRoles
			.Where(r => r.Organization.SiteId != null && siteIds.Contains(r.Organization.SiteId.Value) && r.IsPrimaryContact)
			.Select(r => new { r.OrganizationId, r.OperationalCycleId, SiteId = r.Organization.SiteId!.Value, r.Person.DisplayName, r.Person.Email })
			.ToListAsync(cancellationToken);
		var counting = await SiteEngine.Identity.RoleTerms.CountingCyclesAsync(
			db, contactRows.Select(r => r.OrganizationId).Distinct().ToList(), DateTimeOffset.UtcNow, cancellationToken);
		var contactsBySite = contactRows
			.Where(r => SiteEngine.Identity.RoleTerms.Counts(r.OrganizationId, r.OperationalCycleId, counting))
			.Select(r => new { r.SiteId, r.DisplayName, r.Email })
			.GroupBy(x => x.SiteId)
			.ToDictionary(g => g.Key, g => g.First());

		var lastLoginBySite = await db.LoginHistories
			.Where(h => h.SiteId != null && siteIds.Contains(h.SiteId.Value))
			.GroupBy(h => h.SiteId!.Value)
			.Select(g => new { SiteId = g.Key, LastLogin = g.Max(h => h.LoginUtc) })
			.ToDictionaryAsync(x => x.SiteId, x => x.LastLogin, cancellationToken);

		var adminUserIdsBySite = (await db.OrganizationRoles
			.Where(r => r.Organization.SiteId != null && siteIds.Contains(r.Organization.SiteId.Value)
				&& r.Role != null && r.Role >= SiteRole.SiteAdmin)
			.Select(r => new { SiteId = r.Organization.SiteId!.Value, r.Person.IdentityUserId })
			.ToListAsync(cancellationToken))
			.GroupBy(x => x.SiteId)
			.ToDictionary(g => g.Key, g => g.Select(x => x.IdentityUserId).ToHashSet());

		var loginRows = await db.LoginHistories
			.Where(h => h.SiteId != null && siteIds.Contains(h.SiteId.Value))
			.Select(h => new { SiteId = h.SiteId!.Value, h.UserId, h.LoginUtc })
			.ToListAsync(cancellationToken);

		var lastAdminLoginBySite = new Dictionary<Guid, DateTimeOffset>();
		foreach (var group in loginRows.GroupBy(x => x.SiteId))
		{
			if (!adminUserIdsBySite.TryGetValue(group.Key, out var adminIds))
				continue;

			var adminLoginTimes = group.Where(x => adminIds.Contains(x.UserId)).Select(x => x.LoginUtc).ToList();
			if (adminLoginTimes.Count > 0)
				lastAdminLoginBySite[group.Key] = adminLoginTimes.Max();
		}

		return siteIds.ToDictionary(id => id, id =>
		{
			contactsBySite.TryGetValue(id, out var contact);
			lastLoginBySite.TryGetValue(id, out var lastLogin);
			lastAdminLoginBySite.TryGetValue(id, out var lastAdminLogin);

			return new SiteActivity(
				contact?.DisplayName,
				contact?.Email,
				lastLoginBySite.ContainsKey(id) ? lastLogin : null,
				lastAdminLoginBySite.ContainsKey(id) ? lastAdminLogin : null);
		});
	}

	public async Task<SiteAdminResult> UpdateDomainSettingsAsync(
		Guid siteId, string hostname, string domain, CancellationToken cancellationToken = default)
	{
		hostname = hostname.Trim().ToLowerInvariant();
		domain = domain.Trim().ToLowerInvariant();

		if (string.IsNullOrWhiteSpace(hostname))
			return new SiteAdminResult(false, "Hostname is required.");

		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var site = await db.Sites.FirstOrDefaultAsync(s => s.Id == siteId, cancellationToken);
		if (site is null)
			return new SiteAdminResult(false, "Site not found.");

		if (await db.Sites.AnyAsync(s => s.Id != siteId && s.Hostname == hostname, cancellationToken))
			return new SiteAdminResult(false, $"Hostname \"{hostname}\" is already in use.");

		if (!string.IsNullOrEmpty(domain) && await db.Sites.AnyAsync(s => s.Id != siteId && s.Domain == domain, cancellationToken))
			return new SiteAdminResult(false, $"Domain \"{domain}\" is already in use.");

		site.Hostname = hostname;
		site.Domain = domain;
		site.UpdatedAtUtc = DateTimeOffset.UtcNow;

		try
		{
			await db.SaveChangesAsync(cancellationToken);
		}
		catch (DbUpdateException)
		{
			return new SiteAdminResult(false, "Could not save — the hostname or domain may already be in use.");
		}

		return new SiteAdminResult(true, null, site);
	}

	// Site Name and PTA ID # — the two identity fields CreateSiteAsync
	// validates at creation but nothing since has let an admin revisit. A
	// SiteName change makes the already-generated LogoUrl stale (the old
	// name is baked into its pixels), so this regenerates it in the same
	// request instead of leaving an admin to notice and click "Regenerate"
	// separately.
	public async Task<SiteAdminResult> UpdateSiteInfoAsync(
		Guid siteId, string siteName, string ptaId, string? externalUrl, string? lastActiveYear,
		CancellationToken cancellationToken = default)
	{
		siteName = siteName.Trim();
		ptaId = ptaId.Trim();
		externalUrl = string.IsNullOrWhiteSpace(externalUrl) ? null : externalUrl.Trim();
		lastActiveYear = string.IsNullOrWhiteSpace(lastActiveYear) ? null : lastActiveYear.Trim();

		if (string.IsNullOrWhiteSpace(siteName))
			return new SiteAdminResult(false, "Site name is required.");
		if (string.IsNullOrWhiteSpace(ptaId))
			return new SiteAdminResult(false, "PTA ID # is required.");
		if (ptaId.Length > 8)
			return new SiteAdminResult(false, "PTA ID # must be 8 characters or fewer.");

		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var site = await db.Sites.FirstOrDefaultAsync(s => s.Id == siteId, cancellationToken);
		if (site is null)
			return new SiteAdminResult(false, "Site not found.");

		if (await db.Sites.AnyAsync(s => s.Id != siteId && s.PtaId == ptaId, cancellationToken))
			return new SiteAdminResult(false, $"PTA ID \"{ptaId}\" is already in use.");

		var nameChanged = !string.Equals(site.SiteName, siteName, StringComparison.Ordinal);

		site.SiteName = siteName;
		site.PtaId = ptaId;
		site.ExternalUrl = externalUrl;
		site.LastActiveYear = lastActiveYear;
		site.UpdatedAtUtc = DateTimeOffset.UtcNow;

		if (nameChanged)
		{
			var previousLogoUrl = site.LogoUrl;
			site.LogoUrl = await GenerateLogoAsync(db, site, cancellationToken);
			_logoGenerator.DeleteIfGenerated(previousLogoUrl);
		}

		try
		{
			await db.SaveChangesAsync(cancellationToken);
		}
		catch (DbUpdateException)
		{
			return new SiteAdminResult(false, "Could not save — the PTA ID may already be in use.");
		}

		return new SiteAdminResult(true, null, site);
	}

	// Every color/image field the masthead/footer render (see SiteTheme.cs's
	// Resolved* extensions) plus the two background image slots.
	public async Task<SiteAdminResult> UpdateBrandingAsync(
		Guid siteId, BrandingUpdate branding, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var site = await db.Sites.FirstOrDefaultAsync(s => s.Id == siteId, cancellationToken);
		if (site is null)
			return new SiteAdminResult(false, "Site not found.");

		site.BannerUrl = branding.BannerUrl?.Trim() ?? string.Empty;
		site.PrimaryColor = NullIfBlank(branding.PrimaryColor);
		site.AccentColor = NullIfBlank(branding.AccentColor);
		site.TopBarColor = NullIfBlank(branding.TopBarColor);
		site.FooterColor1 = NullIfBlank(branding.FooterColor1);
		site.FooterColor2 = NullIfBlank(branding.FooterColor2);
		site.FooterColor3 = NullIfBlank(branding.FooterColor3);
		site.FooterColor4 = NullIfBlank(branding.FooterColor4);
		site.PTALogoVariantUrl = NullIfBlank(branding.PTALogoVariantUrl);
		site.DistrictLogoUrl = NullIfBlank(branding.DistrictLogoUrl);
		site.SchoolCrestUrl = NullIfBlank(branding.SchoolCrestUrl);
		site.PartnerLogoUrl = NullIfBlank(branding.PartnerLogoUrl);

		site.UpdatedAtUtc = DateTimeOffset.UtcNow;

		await db.SaveChangesAsync(cancellationToken);

		return new SiteAdminResult(true, null, site);
	}

	private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

	// A group's own two colors (Site admin → Branding → Colors), the rest of
	// the theme worked out from them (SiteColors). Both null: clear every
	// color, so the site follows its parent group's colors (or the default).
	public async Task<SiteAdminResult> UpdateSiteColorsAsync(
		Guid siteId, string? main, string? accent, bool darkText = false, CancellationToken cancellationToken = default)
	{
		SiteColors.Palette? palette = null;
		if (main is not null || accent is not null)
		{
			var m = SiteColors.Normalize(main);
			var a = SiteColors.Normalize(accent);
			if (m is null || a is null)
				return new SiteAdminResult(false, "Pick both colors.");
			// Hard-to-read colors are warned about on Branding, never refused:
			// the group's choice.
			palette = SiteColors.From(m, a, darkText);
		}

		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		var site = await db.Sites.FirstOrDefaultAsync(s => s.Id == siteId, cancellationToken);
		if (site is null)
			return new SiteAdminResult(false, "Site not found.");

		site.PrimaryColor = palette?.Primary;
		site.AccentColor = palette?.Accent;
		site.TopBarColor = palette?.TopBar;
		site.FooterColor1 = palette?.Footer1;
		site.FooterColor2 = palette?.Footer2;
		site.FooterColor3 = palette?.Footer3;
		site.FooterColor4 = palette?.Footer4;
		site.MenuTextColor = palette?.MenuText;
		site.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(cancellationToken);

		return new SiteAdminResult(true, null, site);
	}

	// The site's layout (SiteLayouts): Site admin → Branding → Look.
	public async Task<SiteAdminResult> UpdateLayoutAsync(Guid siteId, string layout, CancellationToken cancellationToken = default)
	{
		if (!SiteLayouts.IsKnown(layout))
			return new SiteAdminResult(false, "That layout isn't one Central Portal offers.");
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		var site = await db.Sites.FirstOrDefaultAsync(s => s.Id == siteId, cancellationToken);
		if (site is null)
			return new SiteAdminResult(false, "Site not found.");
		site.Layout = layout == SiteLayouts.Community ? null : layout;
		// A theme is for one layout: switching away leaves the plain look.
		if (site.ThemeKey is not null && !await db.Themes.AnyAsync(t => t.Key == site.ThemeKey && t.Layout == layout, cancellationToken))
			site.ThemeKey = null;
		site.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(cancellationToken);
		return new SiteAdminResult(true, null, site);
	}

	// Site admin → Branding → Look: the layout, its theme (null: plain) and the
	// group's own choices for the layout's options (none: the theme's). The
	// theme must be one offered to this group's type for that layout, or the
	// one the site already has (a theme no longer offered stays until changed).
	public async Task<SiteAdminResult> UpdateLookAsync(Guid siteId, string layout, string? themeKey,
		IReadOnlyDictionary<string, string>? options, CancellationToken cancellationToken = default)
	{
		if (!SiteLayouts.IsKnown(layout))
			return new SiteAdminResult(false, "That layout isn't one Central Portal offers.");
		if (LayoutOptions.Check(layout, options) is { } problem)
			return new SiteAdminResult(false, problem);
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		var site = await db.Sites.FirstOrDefaultAsync(s => s.Id == siteId, cancellationToken);
		if (site is null)
			return new SiteAdminResult(false, "Site not found.");
		themeKey = string.IsNullOrWhiteSpace(themeKey) ? null : themeKey;
		if (themeKey is not null)
		{
			var theme = await db.Themes.AsNoTracking().FirstOrDefaultAsync(t => t.Key == themeKey, cancellationToken);
			var typeKey = await db.Organizations.Where(o => o.SiteId == siteId).Select(o => o.OrganizationType.Key).FirstOrDefaultAsync(cancellationToken);
			var allowed = theme is not null && theme.Layout == layout &&
				((theme.IsOffered && theme.IsFor(typeKey)) || (site.ThemeKey == themeKey && theme.Status != ReleaseStatus.Retired));
			if (!allowed)
				return new SiteAdminResult(false, "That theme isn't offered for this layout.");
		}
		site.Layout = layout == SiteLayouts.Community ? null : layout;
		site.ThemeKey = themeKey;
		site.LayoutOptionsJson = options is null || options.Count == 0 ? null : System.Text.Json.JsonSerializer.Serialize(options);
		site.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(cancellationToken);
		return new SiteAdminResult(true, null, site);
	}

	// Where the masthead breaks the site's name (Site.NameBreakAfter): null
	// for one line, N for N words on the first line. Site admin → Branding.
	public async Task<SiteAdminResult> UpdateNameBreakAsync(
		Guid siteId, int? breakAfter, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var site = await db.Sites.FirstOrDefaultAsync(s => s.Id == siteId, cancellationToken);
		if (site is null)
			return new SiteAdminResult(false, "Site not found.");

		var words = site.NameAtTop.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
		site.NameBreakAfter = breakAfter is int n && n > 0 && n < words ? n : null;
		site.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(cancellationToken);

		return new SiteAdminResult(true, null, site);
	}

	// The name at the top, when it isn't the whole name (Branding). Empty
	// goes back to the name. A two-line break that no longer fits is dropped.
	public async Task<SiteAdminResult> UpdateHeaderNameAsync(
		Guid siteId, string? headerName, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		var site = await db.Sites.FirstOrDefaultAsync(s => s.Id == siteId, cancellationToken);
		if (site is null)
			return new SiteAdminResult(false, "Site not found.");

		var name = string.IsNullOrWhiteSpace(headerName) ? null : headerName.Trim();
		if (name is { Length: > 100 })
			return new SiteAdminResult(false, "Keep the name at the top to 100 characters.");
		if (string.Equals(name, site.SiteName, StringComparison.Ordinal))
			name = null;
		var changed = name != site.HeaderName;
		site.HeaderName = name;
		if (changed)
			site.NameBreakAfter = null;
		site.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(cancellationToken);
		return new SiteAdminResult(true, null, site);
	}

	// Hides (or puts back) a logo a parent group's site provides.
	public async Task<SiteAdminResult> UpdateLogoHiddenAsync(
		Guid siteId, SiteLogoField field, bool hidden, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		var site = await db.Sites.FirstOrDefaultAsync(s => s.Id == siteId, cancellationToken);
		if (site is null)
			return new SiteAdminResult(false, "Site not found.");

		switch (field)
		{
			case SiteLogoField.SchoolCrest: site.HideSchoolCrest = hidden; break;
			case SiteLogoField.DistrictLogo: site.HideDistrictLogo = hidden; break;
			case SiteLogoField.PartnerLogo: site.HidePartnerLogo = hidden; break;
			default: return new SiteAdminResult(false, "That logo isn't one a parent group provides.");
		}
		site.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(cancellationToken);
		return new SiteAdminResult(true, null, site);
	}

	// Backs every admin-uploaded logo field except LogoUrl (which is always
	// generated, never uploaded — see GeneratePtaLogoAsync). Every
	// organization site can have every logo.
	public async Task<SiteAdminResult> UpdateSiteLogoAsync(
		Guid siteId, SiteLogoField field, string? url, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var site = await db.Sites.FirstOrDefaultAsync(s => s.Id == siteId, cancellationToken);
		if (site is null)
			return new SiteAdminResult(false, "Site not found.");

		switch (field)
		{
			case SiteLogoField.PTALogoVariant:
				site.PTALogoVariantUrl = url;
				break;
			case SiteLogoField.SchoolCrest:
				site.SchoolCrestUrl = url;
				break;
			case SiteLogoField.DistrictLogo:
				site.DistrictLogoUrl = url;
				break;
			case SiteLogoField.PartnerLogo:
				site.PartnerLogoUrl = url;
				break;
		}
		// Removing an upload brings back the parent group's logo, if any.
		if (url is null)
		{
			switch (field)
			{
				case SiteLogoField.SchoolCrest: site.HideSchoolCrest = false; break;
				case SiteLogoField.DistrictLogo: site.HideDistrictLogo = false; break;
				case SiteLogoField.PartnerLogo: site.HidePartnerLogo = false; break;
			}
		}

		site.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(cancellationToken);

		return new SiteAdminResult(true, null, site);
	}

	// Explicit admin-requested regeneration ("Generate PTA Logo" button) —
	// always renders a fresh PNG and replaces LogoUrl, deleting the old
	// generated file. Never called automatically; see EnsureGeneratedLogoAsync
	// for the one-time lazy fallback a masthead render triggers instead.
	public async Task<SiteAdminResult> GeneratePtaLogoAsync(Guid siteId, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var site = await db.Sites.FirstOrDefaultAsync(s => s.Id == siteId, cancellationToken);
		if (site is null)
			return new SiteAdminResult(false, "Site not found.");
		if (!await UsesPtaLogoAsync(db, siteId, cancellationToken))
			return new SiteAdminResult(false, "Generated logos are PTA logos, so they're only for PTAs. Upload this group's own logo instead.");

		var previousUrl = site.LogoUrl;
		site.LogoUrl = await GenerateLogoAsync(db, site, cancellationToken);
		site.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(cancellationToken);

		_logoGenerator.DeleteIfGenerated(previousUrl);

		return new SiteAdminResult(true, null, site);
	}

	// Lazy fallback for a site that has never had a LogoUrl generated (e.g.
	// created before this feature, or before an admin ever clicked
	// "Generate PTA Logo"). Generates and persists once, then never again —
	// a site with an existing LogoUrl is returned unchanged. Called from
	// OrganizationLayout on render, not from any admin action.
	public async Task<string?> EnsureGeneratedLogoAsync(Guid siteId, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var site = await db.Sites.FirstOrDefaultAsync(s => s.Id == siteId, cancellationToken);
		if (site is null)
			return null;

		if (!string.IsNullOrWhiteSpace(site.LogoUrl))
			return site.LogoUrl;
		if (!await UsesPtaLogoAsync(db, siteId, cancellationToken))
			return null;

		site.LogoUrl = await GenerateLogoAsync(db, site, cancellationToken);
		site.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(cancellationToken);

		return site.LogoUrl;
	}

	// Regenerates LogoUrl for every organization site (never the Portal
	// site itself — it isn't a PTA/PTSA org and the template isn't meant for
	// it) using whatever template/fallback is currently configured. Backs the
	// Branding page's "Create/Recreate Logos for Existing Sites" button — the
	// one place an admin can re-stamp every already-created site after
	// uploading a template for the first time, or after replacing one.
	public async Task<int> RegenerateAllLogosAsync(CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var config = await db.PortalConfigs.FirstOrDefaultAsync(c => c.Id == SeedData.DefaultGlobalConfigId, cancellationToken);
		var sites = await db.Sites.Where(s => s.SiteType != SiteType.Portal).ToListAsync(cancellationToken);
		var ptaSiteIds = (await db.Organizations
			.Where(o => o.SiteId != null && o.OrganizationType.LogoRule == TypeLogoRule.PtaTemplate)
			.Select(o => o.SiteId!.Value)
			.ToListAsync(cancellationToken)).ToHashSet();

		foreach (var site in sites)
		{
			var previousUrl = site.LogoUrl;
			// A PTA gets a fresh PTA logo; any other group loses one it was
			// given by mistake (it shows its name, or the logo it uploads).
			site.LogoUrl = ptaSiteIds.Contains(site.Id) ? await GenerateLogoAsync(site, config, cancellationToken) : null;
			site.UpdatedAtUtc = DateTimeOffset.UtcNow;
			_logoGenerator.DeleteIfGenerated(previousUrl);
		}

		await db.SaveChangesAsync(cancellationToken);

		return sites.Count;
	}

	// The generated logo (template or badge) is a PTA logo, so only sites
	// whose type's logo rule says so (the PTA type) get one.
	private static async Task<bool> UsesPtaLogoAsync(AppDbContext db, Guid siteId, CancellationToken cancellationToken) =>
		await db.Organizations.Where(o => o.SiteId == siteId).Select(o => o.OrganizationType.LogoRule).FirstOrDefaultAsync(cancellationToken) == TypeLogoRule.PtaTemplate;

	// Single-site callers (GeneratePtaLogoAsync, EnsureGeneratedLogoAsync,
	// CreateSiteAsync) fetch PortalConfig fresh each time; RegenerateAllLogosAsync
	// fetches it once and passes it straight to the config-taking overload below,
	// so a bulk run doesn't re-query the same singleton row per site.
	private async Task<string?> GenerateLogoAsync(AppDbContext db, Site site, CancellationToken cancellationToken)
	{
		var config = await db.PortalConfigs.FirstOrDefaultAsync(c => c.Id == SeedData.DefaultGlobalConfigId, cancellationToken);
		return await GenerateLogoAsync(site, config, cancellationToken);
	}

	// Prefers the global logo template (an admin-calibrated design with the
	// site name stamped on) when one is configured in Global Settings; falls
	// back to the code-drawn badge otherwise, including when the template
	// exists in PortalConfig but its file has gone missing from disk.
	private async Task<string?> GenerateLogoAsync(Site site, PortalConfig? config, CancellationToken cancellationToken)
	{
		var fromTemplate = config is null
			? null
			: await _logoGenerator.GenerateFromTemplateAsync(site.Id, site.SiteName, config, cancellationToken);

		return fromTemplate ?? await _logoGenerator.GenerateAsync(site.Id, site.SiteName, cancellationToken);
	}

	public static string SlugifyHostname(string siteName)
	{
		if (string.IsNullOrWhiteSpace(siteName))
			return string.Empty;

		var sb = new StringBuilder();
		var lastWasHyphen = false;

		foreach (var c in siteName.Trim().ToLowerInvariant())
		{
			if (char.IsLetterOrDigit(c))
			{
				sb.Append(c);
				lastWasHyphen = false;
			}
			else if (!lastWasHyphen && sb.Length > 0)
			{
				sb.Append('-');
				lastWasHyphen = true;
			}
		}

		return sb.ToString().TrimEnd('-');
	}
}
