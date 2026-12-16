using SiteEngine.Enums;

namespace SiteEngine.Entities;

// Global fallback theme — used when neither a Site nor any ancestor site
// defines a given value. Kept in sync with the CSS var() fallbacks in
// OrganizationLayout.razor.css so a site with nothing configured still
// renders sensibly even before Site data has loaded.
public static class SiteThemeDefaults
{
	public const string PrimaryColor = "#1F3A5F";
	public const string AccentColor = "#2E86AB";
	public const string TopBarColor = "#0F2440";
	public const string FooterColor1 = "#1F3A5F";
	public const string FooterColor2 = "#173252";
	public const string FooterColor3 = "#102540";
	public const string FooterColor4 = "#0A1930";
}

// Resolves a Site's effective theme: the Site's own value, else the nearest
// ancestor site's (Site.AncestorSites: its Organization's parent's site, and
// so on up, any depth), else the global default.
public static class SiteThemeExtensions
{
	public static string ResolvedPrimaryColor(this Site site) =>
		Resolve(site, s => s.PrimaryColor) ?? SiteThemeDefaults.PrimaryColor;

	public static string ResolvedAccentColor(this Site site) =>
		Resolve(site, s => s.AccentColor) ?? SiteThemeDefaults.AccentColor;

	public static string ResolvedTopBarColor(this Site site) =>
		Resolve(site, s => s.TopBarColor) ?? SiteThemeDefaults.TopBarColor;

	// From the same site as the main color, so a parent's black text never
	// lands on a child's own dark color.
	public static string ResolvedMenuTextColor(this Site site) =>
		(site.FooterColor1 is { Length: > 0 }
			? site.MenuTextColor
			: site.AncestorSites.FirstOrDefault(a => a.FooterColor1 is { Length: > 0 })?.MenuTextColor)
		?? SiteColors.LightText;

	public static string ResolvedFooterColor1(this Site site) =>
		Resolve(site, s => s.FooterColor1) ?? SiteThemeDefaults.FooterColor1;

	public static string ResolvedFooterColor2(this Site site) =>
		Resolve(site, s => s.FooterColor2) ?? SiteThemeDefaults.FooterColor2;

	public static string ResolvedFooterColor3(this Site site) =>
		Resolve(site, s => s.FooterColor3) ?? SiteThemeDefaults.FooterColor3;

	public static string ResolvedFooterColor4(this Site site) =>
		Resolve(site, s => s.FooterColor4) ?? SiteThemeDefaults.FooterColor4;

	// No global default for images: unset everywhere means no image.
	public static string? ResolvedMenuBackgroundImageUrl(this Site site) =>
		Resolve(site, s => s.MenuBackgroundImageUrl);

	public static string? ResolvedPageBackgroundImageUrl(this Site site) =>
		Resolve(site, s => s.PageBackgroundImageUrl);

	// Each logo: the site's own, else what a parent group's site provides,
	// unless this site hid that (Hide*).
	public static string? ResolvedDistrictLogoUrl(this Site site) =>
		Own(site.DistrictLogoUrl) ?? (site.HideDistrictLogo ? null : InheritedDistrictLogo(site)?.Url);

	// The site's own school crest, else the nearest ancestor's district logo
	// (an ancestor's own crest is its school's, not this one's).
	public static string? ResolvedSchoolCrestUrl(this Site site) =>
		Own(site.SchoolCrestUrl) ?? (site.HideSchoolCrest ? null : InheritedSchoolCrest(site)?.Url);

	public static string? ResolvedPartnerLogoUrl(this Site site) =>
		Own(site.PartnerLogoUrl) ?? (site.HidePartnerLogo ? null : InheritedPartnerLogo(site)?.Url);

	// What a parent group's site provides for each logo, and whose it is.
	public static (string Url, Site From)? InheritedDistrictLogo(this Site site) => Inherited(site, a => a.DistrictLogoUrl);
	public static (string Url, Site From)? InheritedSchoolCrest(this Site site) => Inherited(site, a => a.DistrictLogoUrl);
	public static (string Url, Site From)? InheritedPartnerLogo(this Site site) => Inherited(site, a => a.PartnerLogoUrl);

	private static (string Url, Site From)? Inherited(Site site, Func<Site, string?> selector) =>
		site.AncestorSites.Where(a => !string.IsNullOrWhiteSpace(selector(a))).Select(a => ((string Url, Site From)?)(selector(a)!, a)).FirstOrDefault();

	private static string? Own(string? url) => string.IsNullOrWhiteSpace(url) ? null : url;

	private static string? Resolve(Site site, Func<Site, string?> selector) =>
		site.AncestorSites.Prepend(site).Select(selector).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
}
