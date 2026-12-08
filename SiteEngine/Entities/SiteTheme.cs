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

	public static string? ResolvedDistrictLogoUrl(this Site site) =>
		Resolve(site, s => s.DistrictLogoUrl);

	// The site's own school crest, else the nearest ancestor's district logo
	// (an ancestor's own crest is its school's, not this one's).
	public static string? ResolvedSchoolCrestUrl(this Site site) =>
		!string.IsNullOrWhiteSpace(site.SchoolCrestUrl)
			? site.SchoolCrestUrl
			: site.AncestorSites.Select(a => a.DistrictLogoUrl).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

	public static string? ResolvedPartnerLogoUrl(this Site site) =>
		Resolve(site, s => s.PartnerLogoUrl);

	private static string? Resolve(Site site, Func<Site, string?> selector) =>
		site.AncestorSites.Prepend(site).Select(selector).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
}
