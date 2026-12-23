using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using SiteEngine.Data;
using SiteEngine.Entities;
using SiteEngine.Enums;
using WebApp.Services;

namespace WebApp.Components.Layout;

public abstract class SiteLayoutBase : LayoutComponentBase
{
	[Inject]
	protected NavigationManager NavigationManager { get; set; } = default!;

	[Inject]
	protected AuthenticationStateProvider AuthenticationStateProvider { get; set; } = default!;

	[Inject]
	protected SiteRoleResolver SiteRoleResolver { get; set; } = default!;

	// Site admin, for everyone who can change something there: the group's
	// admins, anyone who can post, and anyone with a website edit right (the
	// menu, every page, the home boxes, or one section's pages through its
	// "Roles that can edit" roles). Site admin shows each person only their tabs.
	protected bool ShowAdminLink { get; private set; }

	[Inject]
	protected WebsiteRightsService WebsiteRights { get; set; } = default!;

	[Inject]
	protected SiteMenuService SiteMenu { get; set; } = default!;

	[Inject]
	protected SiteEngine.Tools.IToolAccess ToolAccess { get; set; } = default!;

	// Can post to the website (the Website's PostContent action): officers
	// and admins by default, or anyone whose role adds it.
	protected bool ShowPostLink { get; private set; }

	protected bool IsAuthenticated { get; private set; }

	// Null = anonymous. Non-null = authenticated — Viewer at minimum, even
	// when the user has no role in the site's Organization at all.
	protected SiteRole? CurrentRole { get; private set; }

	// siteId is the site to resolve the role against. Pass null when the
	// caller doesn't have a real site to scope against yet — the user still
	// resolves to Viewer rather than silently staying unauthenticated-looking.
	protected async Task RefreshUserStateAsync(Guid? siteId = null)
	{
		var authState = await AuthenticationStateProvider.GetAuthenticationStateAsync();
		var user = authState.User;
		IsAuthenticated = user.Identity?.IsAuthenticated ?? false;

		if (!IsAuthenticated)
		{
			ShowAdminLink = false;
			ShowPostLink = false;
			CurrentRole = null;
			return;
		}

		var identityUserId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

		CurrentRole = identityUserId is not null && siteId is not null
			? await SiteRoleResolver.ResolveAsync(identityUserId, siteId.Value)
			: SiteRole.Viewer;

		var website = siteId is null ? null : await ToolAccess.ForCurrentSiteAsync(SiteEngine.Tools.WebsiteManifest.Name);
		ShowPostLink = website?.Has(SiteEngine.Tools.WebsiteManifest.Keys.PostContent) == true;
		ShowAdminLink = CurrentRole is SiteRole.SiteAdmin or SiteRole.SuperAdmin || ShowPostLink
			|| website?.Has(SiteEngine.Tools.WebsiteManifest.Keys.EditSchedule) == true;

		// Someone with a role here may edit pages without being an admin or
		// poster; a visitor with no role can't, so skip the lookup for them.
		if (!ShowAdminLink && siteId is not null && CurrentRole > SiteRole.Viewer)
			ShowAdminLink = (await WebsiteRights.ForCurrentSiteAsync()).Any(await SiteMenu.ListForEditingAsync(siteId.Value));
	}

	// True once RefreshMembersOnlyGateAsync has run and decided the current
	// visitor should NOT see this site's real content — call sites render a
	// gate page instead of @Body in that case. IsAuthenticated (already set
	// by RefreshUserStateAsync) tells the gate page which message to show:
	// "log in" vs. "you're logged in, but not a member of this site."
	[Inject]
	protected FastInfoService FastInfoService { get; set; } = default!;

	// Footer quick links: the site's Organization's own links (any platform —
	// see CLAUDE.md §0a and OrganizationLink), managed on the Organization's
	// General information tab.
	protected IReadOnlyList<CommunityLink> QuickLinks { get; private set; } = [];

	[Inject]
	protected TerminologyService TerminologyService { get; set; } = default!;

	// The community's own words (Organization Type → Terminology): "Troop"
	// and "Troop Number" for Scouts, "School" and "PTA ID" for PTA, and
	// whether it has child organizations to list. Null until the site has
	// an Organization.
	protected SiteTerms? Terms { get; private set; }

	// Footer quick links and terminology, both from the site's Organization.
	protected async Task RefreshQuickLinksAsync(Site? site)
	{
		QuickLinks = site is null ? [] : await FastInfoService.GetLinksForSiteAsync(site.Id);
		Terms = site is null ? null : await TerminologyService.GetSiteTermsAsync(site.Id);
	}

	// "PTA ID# 12345678" / "Troop Number 123" for the footer's legal line.
	// Falls back to the legacy Site.PtaId until the site has an Organization.
	protected string? FooterIdText(Site? site)
	{
		if (Terms is not null)
			return Terms.IdentifierValue is null ? null : $"{Terms.IdentifierLabel} {Terms.IdentifierValue}";
		return !string.IsNullOrWhiteSpace(site?.PtaId) && site.PtaId != "00000000" ? $"PTA ID# {site.PtaId}" : null;
	}

	protected bool IsBlockedByMembersOnly { get; private set; }

	// A MembersOnly site hides ALL of its content — public and private alike
	// — from everyone except an actual member of THAT site (and a global
	// SuperAdmin, who needs to be able to review a site before it goes live
	// without first being enrolled as one of its members). This is
	// deliberately stricter than "logged in": CurrentRole already reflects
	// SiteRoleResolver scoped to this exact site (Viewer is the floor for
	// any authenticated user with no role here at all — see
	// RefreshUserStateAsync), so "genuinely a member" is CurrentRole > Viewer.
	// A Global Admin already resolves to SuperAdmin on every site, and an
	// admin of a parent with an Administrative grant to SiteAdmin. Call after
	// RefreshUserStateAsync(site.Id) has set CurrentRole for THIS site.
	//
	// A site that isn't live yet (Pending, e.g. built but not approved) or is
	// paused (Inactive) follows the same rule, but everyone else sees the
	// group's directory listing at the site's own address (IsBlockedNotLive,
	// NotLiveGate) with a Log in link, and those allowed in see the real site
	// under a preview banner (IsPreview). So someone is invited to preview a
	// site by giving them a role on it first.
	//
	// Account pages (/login and friends) are never gated: they're how you
	// get past the gate. Nor are /privacy and /young-members, the promises
	// anyone signing in may want to read. Visitors who can't see inside a
	// site that isn't live get the site's frame with only Home in its menu
	// (IsLimitedMenu), on the gate and on those open pages alike.
	protected bool IsBlockedNotLive { get; private set; }
	protected bool IsLimitedMenu { get; private set; }
	protected bool IsPreview { get; private set; }

	public static bool IsNotLive(SiteStatus status) => status is SiteStatus.Pending or SiteStatus.Inactive;

	private static readonly string[] AccountPaths = ["login", "logout", "auth", "complete-profile", "banned", "email-repair", "privacy", "young-members"];

	public static bool IsAccountPage(string relativePath)
	{
		var first = relativePath.Split('?', '#')[0].Trim('/').Split('/')[0];
		return AccountPaths.Contains(first, StringComparer.OrdinalIgnoreCase);
	}

	protected async Task RefreshMembersOnlyGateAsync(Site? site)
	{
		IsBlockedByMembersOnly = false;
		IsBlockedNotLive = false;
		IsPreview = false;
		IsLimitedMenu = false;

		var notLive = site is not null && IsNotLive(site.SiteStatus);
		if (site is null || (!notLive && site.SiteStatus != SiteStatus.MembersOnly))
			return;

		var allowed = await CanSeeInsideAsync();
		IsLimitedMenu = notLive && !allowed;
		if (IsAccountPage(NavigationManager.ToBaseRelativePath(NavigationManager.Uri)))
			return;

		if (notLive)
		{
			IsPreview = allowed;
			IsBlockedNotLive = !allowed;
		}
		else
			IsBlockedByMembersOnly = !allowed;
	}

	// A role here, through a grant, or Global Admin (see SiteRoleResolver).
	private Task<bool> CanSeeInsideAsync() =>
		Task.FromResult(IsAuthenticated && CurrentRole > SiteRole.Viewer);

	// CSS custom properties consumed by OrganizationLayout.razor.css
	// (--primary-color, --accent-color, --top-bar-color, --footer-color-1..4,
	// --menu-text-color: white or black text on --footer-color-1).
	// Returns "" (no inline style) while
	// site is still null/loading — CSS var() fallbacks cover that gap.
	// Public (not just protected) so admin pages that don't inherit this base
	// — e.g. SiteDetail.razor's live Branding preview — can reuse the exact
	// same variable names a real masthead consumes.
	// The site's colors as CSS variables. A theme's main and accent colors
	// come after the site's own (the group's colors always win) and before
	// what a parent group's site sets.
	public static string ThemeStyle(Site? site, WebApp.Services.ThemeManifest? theme = null)
	{
		if (site is null)
			return string.Empty;

		var primary = Own(site.PrimaryColor) ?? theme?.Colors?.Main ?? site.ResolvedPrimaryColor();
		var accent = Own(site.AccentColor) ?? theme?.Colors?.Accent ?? site.ResolvedAccentColor();
		// A theme's main color also colors the menu and footer, in darker
		// shades, unless the site (or a parent's site) set footer colors.
		var themeMain = Own(site.PrimaryColor) is null && Own(site.FooterColor1) is null ? theme?.Colors?.Main : null;
		string Footer(string? own, Func<string> resolved, int dark) =>
			Own(own) ?? (themeMain is null ? resolved() : dark == 0 ? themeMain : $"color-mix(in srgb, {themeMain} {100 - dark}%, #000)");
		return $"--primary-color:{primary};" +
			$"--accent-color:{accent};" +
			$"--top-bar-color:{site.ResolvedTopBarColor()};" +
			$"--footer-color-1:{Footer(site.FooterColor1, site.ResolvedFooterColor1, 0)};" +
			$"--menu-text-color:{site.ResolvedMenuTextColor()};" +
			$"--footer-color-2:{Footer(site.FooterColor2, site.ResolvedFooterColor2, 15)};" +
			$"--footer-color-3:{Footer(site.FooterColor3, site.ResolvedFooterColor3, 30)};" +
			$"--footer-color-4:{Footer(site.FooterColor4, site.ResolvedFooterColor4, 45)};";
	}

	private static string? Own(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
