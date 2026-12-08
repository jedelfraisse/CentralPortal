namespace SiteEngine.Enums;

// Whether a site shows the site notice strip (see SiteNoticeService). Stored as
// int; keep the explicit values.
public enum SiteNoticeMode
{
	// Show it when the Portal-wide setting is on (PortalConfig.ShowSiteNotice).
	FollowPortal = 0,

	// Always show it, whatever the Portal setting says (e.g. a demo site).
	Show = 1,

	// Never show it on this site.
	Hide = 2,
}
