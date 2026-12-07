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

	protected bool ShowAdminLink { get; private set; }

	protected bool IsAuthenticated { get; private set; }

	// Null = anonymous. Non-null = authenticated — Viewer at minimum, even
	// when the user has no SiteUserRole for the site at all.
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
			CurrentRole = null;
			return;
		}

		var identityUserId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

		CurrentRole = identityUserId is not null && siteId is not null
			? await SiteRoleResolver.ResolveAsync(identityUserId, siteId.Value)
			: SiteRole.Viewer;

		ShowAdminLink = CurrentRole is SiteRole.SiteAdmin or SiteRole.DivisionAdmin or SiteRole.SuperAdmin;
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
	// and "Troop Number" for Scouts, "Local Unit" and "PTA ID" for PTA. Null
	// until the site has an Organization.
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

	// "Local Units" / "Troops": what this site's member groups are called.
	protected string ChildGroupsName => Terms?.ChildLevelPlural ?? "Local Units";

	protected bool IsBlockedByMembersOnly { get; private set; }

	// A MembersOnly site hides ALL of its content — public and private alike
	// — from everyone except an actual member of THAT site (and a global
	// SuperAdmin, who needs to be able to review a site before it goes live
	// without first being enrolled as one of its members). This is
	// deliberately stricter than "logged in": CurrentRole already reflects
	// SiteRoleResolver scoped to this exact site (Viewer is the floor for
	// any authenticated user with no real SiteUserRole here at all — see
	// RefreshUserStateAsync), so "genuinely a member" is CurrentRole > Viewer.
	// Call after RefreshUserStateAsync(site.Id) has set CurrentRole for THIS
	// site — resolving SuperAdmin separately against the Portal site's own id,
	// since SiteRoleResolver only ever looks at SiteUserRole rows for the
	// site id it's given, and a SuperAdmin has no reason to hold one for
	// every site they might need to preview.
	//
	// A site that isn't live yet (Pending, e.g. built but not approved) or is
	// paused (Inactive) follows the same rule, but everyone else sees the
	// group's directory listing at the site's own address (IsBlockedNotLive,
	// NotLiveGate) with a Log in link, and those allowed in see the real site
	// under a preview banner (IsPreview). So someone is invited to preview a
	// site by giving them a role on it first.
	//
	// Account pages (/login and friends) are never gated: they're how you
	// get past the gate. Nor is /privacy, which anyone signing in may want.
	protected bool IsBlockedNotLive { get; private set; }
	protected bool IsPreview { get; private set; }

	public static bool IsNotLive(SiteStatus status) => status is SiteStatus.Pending or SiteStatus.Inactive;

	private static readonly string[] AccountPaths = ["login", "logout", "auth", "complete-profile", "banned", "email-repair", "privacy"];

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

		var notLive = site is not null && IsNotLive(site.SiteStatus);
		if (site is null || (!notLive && site.SiteStatus != SiteStatus.MembersOnly))
			return;

		var allowed = await CanSeeInsideAsync();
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

	// A role on this site (or DivisionAdmin on its parent), or SuperAdmin.
	private async Task<bool> CanSeeInsideAsync()
	{
		if (!IsAuthenticated)
			return false;
		if (CurrentRole > SiteRole.Viewer)
			return true;

		var authState = await AuthenticationStateProvider.GetAuthenticationStateAsync();
		var identityUserId = authState.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

		var portalRole = identityUserId is not null
			? await SiteRoleResolver.ResolveAsync(identityUserId, SeedData.DefaultPortalSiteId)
			: SiteRole.Viewer;

		return portalRole == SiteRole.SuperAdmin;
	}

	// CSS custom properties consumed by CityWideLayout.css / UnitLayout.razor.css
	// (--primary-color, --accent-color, --top-bar-color, --footer-color-1..4).
	// Centralized here so Division and Local Unit layouts resolve/name the
	// same theme variables identically. Returns "" (no inline style) while
	// site is still null/loading — CSS var() fallbacks cover that gap.
	// Public (not just protected) so admin pages that don't inherit this base
	// — e.g. SiteDetail.razor's live Branding preview — can reuse the exact
	// same variable names a real masthead consumes.
	public static string ThemeStyle(Site? site)
	{
		if (site is null)
			return string.Empty;

		return $"--primary-color:{site.ResolvedPrimaryColor()};" +
			$"--accent-color:{site.ResolvedAccentColor()};" +
			$"--top-bar-color:{site.ResolvedTopBarColor()};" +
			$"--footer-color-1:{site.ResolvedFooterColor1()};" +
			$"--footer-color-2:{site.ResolvedFooterColor2()};" +
			$"--footer-color-3:{site.ResolvedFooterColor3()};" +
			$"--footer-color-4:{site.ResolvedFooterColor4()};";
	}

	// Each masthead logo needs its own width/height/fit behavior (not just a
	// shared color/size CSS var), so unlike ThemeStyle this is computed
	// per-<img> rather than once for the whole shell — see DivisionLayout.razor.
	// width/height fall back to the site's masthead default box (88x220) when
	// a logo has no size of its own; explicit width+height plus object-fit is
	// what actually enforces "the logo is exactly this size" — a CSS
	// max-width/max-height alone only caps it, it doesn't fix it.
	public static string LogoBoxStyle(Site? site, int? width, int? height, bool preserveAspectRatio)
	{
		var w = width ?? site?.MastheadLogoDefaultWidth ?? 260;
		var h = height ?? site?.MastheadLogoDefaultHeight ?? 110;
		var fit = preserveAspectRatio ? "contain" : "fill";
		return $"width:{w}px;height:{h}px;object-fit:{fit};";
	}
}
