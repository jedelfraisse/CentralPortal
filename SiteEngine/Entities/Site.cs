using System.ComponentModel.DataAnnotations.Schema;
using SiteEngine.Enums;

namespace SiteEngine.Entities;

public class Site
{
	public Guid Id { get; set; } = Guid.NewGuid();

	public string PtaId { get; set; } = "00000000";

	public string Hostname { get; set; } = string.Empty;
	public string Domain { get; set; } = string.Empty;

	public SiteType SiteType { get; set; } = SiteType.Organization;

	// The websites of this site's Organization's ancestors, nearest first
	// (a school's council, then its state). Not stored: a site's parent is
	// its Organization's parent's site, at any depth. Loaded with the site
	// (SiteAncestry.LoadAncestorSitesAsync) so colors and images it leaves
	// unset can come from the nearest ancestor that sets them (SiteTheme.cs).
	[NotMapped]
	public List<Site> AncestorSites { get; set; } = [];

	public string SiteName { get; set; } = string.Empty;

	// How the name reads in the masthead: null is one line (shrinking to
	// fit), N puts its first N words on the first line and the rest on a
	// second. Chosen on Site admin → Branding, which previews it. A value
	// that no longer fits the name (renamed shorter) means one line.
	public int? NameBreakAfter { get; set; }

	// The name in the masthead when it isn't the whole SiteName: "Bayside
	// Elementary PTA" for "Bayside Elementary School Parent Teacher
	// Association". Set on Site admin → Branding; page titles and listings
	// keep SiteName.
	public string? HeaderName { get; set; }

	public string NameAtTop => string.IsNullOrWhiteSpace(HeaderName) ? SiteName : HeaderName.Trim();

	// The masthead's lines, from NameAtTop and NameBreakAfter.
	public IReadOnlyList<string> NameLines()
	{
		var words = NameAtTop.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		return NameBreakAfter is int n && n > 0 && n < words.Length
			? [string.Join(' ', words[..n]), string.Join(' ', words[n..])]
			: [NameAtTop];
	}

	// This site's generated PTA-style masthead logo (site name + tagline
	// baked into a PNG by PtaLogoGenerationService) — never hand-uploaded.
	// Null until first generated; SiteLayoutBase/*Layout.razor generate and
	// persist one lazily on first render if still unset. Regenerated only
	// when an admin clicks "Generate PTA Logo" (SiteAdminService.GeneratePtaLogoAsync).
	public string? LogoUrl { get; set; }

	public string BannerUrl { get; set; } = string.Empty;

	// Optional admin-uploaded alternate/official PTA logo, shown alongside
	// the generated LogoUrl rather than replacing it.
	public string? PTALogoVariantUrl { get; set; }

	// City/school-district partner logo shown alongside this site's own
	// logo (e.g. a city or school system seal). Optional — sites without one
	// configured simply don't render a partner logo slot. Inherited from the
	// nearest ancestor site that sets one (SiteThemeExtensions).
	public string? PartnerLogoUrl { get; set; }

	// A logo a parent group's site provides, hidden on this one (Site admin →
	// Branding → Remove; Put it back undoes it). This site's own upload
	// always shows. Not passed down: a child site decides for itself.
	public bool HideSchoolCrest { get; set; }
	public bool HideDistrictLogo { get; set; }
	public bool HidePartnerLogo { get; set; }

	// School district/city logo. A site with no value of its own uses the
	// nearest ancestor site's (SiteThemeExtensions.ResolvedDistrictLogoUrl).
	public string? DistrictLogoUrl { get; set; }

	// The individual school's crest/seal shown in the masthead. Falls back to
	// the nearest ancestor site's DistrictLogoUrl when unset.
	public string? SchoolCrestUrl { get; set; }

	// The page structure (SiteLayouts): "Community" or "Storefront". Null
	// uses Community.
	public string? Layout { get; set; }

	// The theme (Theme.Key) styling that layout; null or a theme for another
	// layout: the plain look. And the group's own layout options
	// (LayoutOptions), as a JSON object of option key to value; null: the
	// theme's. Site admin → Branding → Look.
	public string? ThemeKey { get; set; }
	public string? LayoutOptionsJson { get; set; }

	// Color theme. Nullable — an unset value falls through to the nearest
	// ancestor site that sets it, then to a global default. See
	// SiteThemeExtensions for the resolution chain.
	public string? PrimaryColor { get; set; }
	public string? AccentColor { get; set; }
	public string? TopBarColor { get; set; }
	public string? FooterColor1 { get; set; }
	public string? FooterColor2 { get; set; }
	public string? FooterColor3 { get; set; }
	public string? FooterColor4 { get; set; }

	// The text on the main color (the menu, the footer's first strip):
	// "#FFFFFF", or "#000000" for a bright main color white doesn't read
	// well on (SiteColors). Inherited with the colors; unset is white.
	public string? MenuTextColor { get; set; }

	public string GiveBacksURL { get; set; } = string.Empty;
	public string FaceBookURL { get; set; } = string.Empty;
	public string TwitterURL { get; set; } = string.Empty;
	public string InstagramURL { get; set; } = string.Empty;
	public string SignUpGeniusURL { get; set; } = string.Empty;

	// Optional link to a site hosted outside this portal (e.g. a school's own
	// existing website). Relevant mainly for ActiveListed/MembersOnly/Pending
	// directory entries; Active sites use the hosted site instead.
	public string? ExternalUrl { get; set; }

	public SiteStatus SiteStatus { get; set; } = SiteStatus.Inactive;
	public string? LastActiveYear { get; set; }

	// Whether search engines may list this site. Off until the site launches:
	// every response then carries "X-Robots-Tag: noindex" (see
	// SearchIndexingPolicy). The Portal starts on; flip a unit's on at launch.
	public bool ShowInSearchEngines { get; set; }

	// The site notice strip (see SiteNoticeService): follow the Portal-wide
	// setting, or always show / never show it here. NoticeText replaces the
	// Portal's wording on this site ("Demo site: resets at 3:40 PM"); empty
	// uses the Portal's.
	public SiteNoticeMode NoticeMode { get; set; } = SiteNoticeMode.FollowPortal;
	public string? NoticeText { get; set; }

	public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
	public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
