namespace SiteEngine.Entities;

public class PortalConfig
{
	public int Id { get; set; }

	// NEW — required for setup
	public string PortalName { get; set; } = string.Empty;
	public string PortalDomain { get; set; } = string.Empty;

	// Hides the whole installation from search engines, whatever each site's
	// own ShowInSearchEngines says. Turn on for test copies (stage) so they
	// never show up in search. See SearchIndexingPolicy.
	public bool HideFromSearchEngines { get; set; }

	// The site notice: a strip at the top of every page, on every site that
	// follows the Portal (Site.NoticeMode). On by default while Central Portal
	// is in continued development and its data may be reset; turn it off when
	// the public version is released. See SiteNoticeService.
	public bool ShowSiteNotice { get; set; } = true;
	public string SiteNoticeText { get; set; } = DefaultSiteNoticeText;

	public const string DefaultSiteNoticeText =
		"Central Portal is in continued development. Anything entered here may be reset, so please don't add real member information yet.";

	// The wording before 2026-12-23. SeedData swaps it for the default above
	// wherever it was never changed.
	public const string EarlierSiteNoticeText =
		"Central Portal is in early development. Anything entered here may be reset, so please don't add real member information yet.";

	// Retired mail settings: the mail account now lives in MailSettings (the
	// shared Delfraisse.Mail package). WebApp's PortalConfigMailImport copies
	// these over once, then nothing reads them (the setup status falls back to
	// them only before that first copy). Drop them in a later migration.
	public string SmtpHost { get; set; } = string.Empty;
	public int SmtpPort { get; set; } = 587;
	public string SmtpFromAddress { get; set; } = string.Empty;
	public string SmtpUsername { get; set; } = string.Empty;
	public string SmtpPassword { get; set; } = string.Empty;
	public bool UseSsl { get; set; } = true;

	public string SmtpReplyToAddress { get; set; } = string.Empty;

	// Retired too (copied to MailSettings' Mail.Repair* values; md/EmailRepair.md).
	public int EmailRepairFailedAttempts { get; set; }
	public int EmailRepairMaxAttempts { get; set; } = 5;

	// The one global logo template (a real logo graphic, e.g. exported from
	// Canva/PPT/Word) that PtaLogoGenerationService stamps a site's name onto,
	// in place of the code-drawn placeholder badge. Null/empty means no
	// template has been configured yet — generation falls back to the badge.
	// Box coordinates are percentages (0-100) of the template image's own
	// width/height, not pixels, so they stay correct regardless of what size
	// the template was exported at. Set once in Global Admin and reused for
	// every site's logo — see LogoTemplateService.
	public string? LogoTemplateUrl { get; set; }
	public double LogoTemplateBoxXPct { get; set; }
	public double LogoTemplateBoxYPct { get; set; }
	public double LogoTemplateBoxWidthPct { get; set; } = 50;
	public double LogoTemplateBoxHeightPct { get; set; } = 20;
	public string LogoTemplateFontFamily { get; set; } = "Arial Black";
	public string LogoTemplateFontColor { get; set; } = "#000000";
	public string LogoTemplateTextAlign { get; set; } = "Center";
}
