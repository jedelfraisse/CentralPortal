namespace WebApp.Services;

// What a visitor's browser tells us on its own, without asking: which browser
// and device (the User-Agent), and which outside site sent them here (the
// Referer). Recorded only with a successful sign-in (LoginHistory), so
// admins can tell real people from bots and see how people find the portal.
// Only the referring site's name is kept ("google.com"), never the full page
// address, which can carry search terms.
public static class SignInClientInfo
{
	public const int MaxUserAgentLength = 512;
	public const int MaxReferrerLength = 255;

	// First-party cookie holding the outside site a visitor arrived from, for
	// a day. The sign-in request's own Referer is always our login page, so
	// this is how the arrival survives until sign-in. Deleted at sign-in.
	public const string ArrivalCookie = "cp_arrived_from";
	public static readonly TimeSpan ArrivalLifetime = TimeSpan.FromDays(1);

	public static string? CleanUserAgent(string? userAgent)
	{
		var ua = userAgent?.Trim();
		if (string.IsNullOrEmpty(ua))
			return null;
		return ua.Length <= MaxUserAgentLength ? ua : ua[..MaxUserAgentLength];
	}

	// The referring site's host, or null when there's none or it's one of ours
	// (the same host, or the portal's own subdomains / parent domain).
	public static string? ExternalReferrerHost(string? referer, string requestHost)
	{
		if (string.IsNullOrWhiteSpace(referer) || !Uri.TryCreate(referer, UriKind.Absolute, out var uri))
			return null;
		if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
			return null;

		var host = uri.Host.ToLowerInvariant();
		var ours = requestHost.ToLowerInvariant();
		if (host == ours || host.EndsWith("." + ours) || ours.EndsWith("." + host))
			return null;
		// Sibling subdomains of the portal (a unit site linking to the portal).
		var baseDomain = BaseDomain(ours);
		if (baseDomain is not null && (host == baseDomain || host.EndsWith("." + baseDomain)))
			return null;

		if (host.StartsWith("www."))
			host = host[4..];
		return host.Length <= MaxReferrerLength ? host : null;
	}

	// "vbccpta.centralportal.org" -> "centralportal.org"; null for single-label hosts.
	private static string? BaseDomain(string host)
	{
		var parts = host.Split('.');
		return parts.Length >= 2 ? $"{parts[^2]}.{parts[^1]}" : null;
	}

	// "Chrome on Windows", "Safari on iPhone", for admin screens.
	public static string Describe(string? userAgent)
	{
		if (string.IsNullOrWhiteSpace(userAgent))
			return "Unknown";
		var ua = userAgent;

		var bot = ua.Contains("bot", StringComparison.OrdinalIgnoreCase) || ua.Contains("crawler", StringComparison.OrdinalIgnoreCase)
			|| ua.Contains("spider", StringComparison.OrdinalIgnoreCase) || ua.Contains("HeadlessChrome", StringComparison.Ordinal);
		if (bot)
			return "Bot or automated browser";

		var browser =
			ua.Contains("Edg/") ? "Edge"
			: ua.Contains("OPR/") || ua.Contains("Opera") ? "Opera"
			: ua.Contains("SamsungBrowser/") ? "Samsung Internet"
			: ua.Contains("Firefox/") || ua.Contains("FxiOS/") ? "Firefox"
			: ua.Contains("Chrome/") || ua.Contains("CriOS/") ? "Chrome"
			: ua.Contains("Safari/") ? "Safari"
			: "Other browser";

		var device =
			ua.Contains("iPhone") ? "iPhone"
			: ua.Contains("iPad") ? "iPad"
			: ua.Contains("Android") ? "Android"
			: ua.Contains("Windows") ? "Windows"
			: ua.Contains("Mac OS X") || ua.Contains("Macintosh") ? "Mac"
			: ua.Contains("CrOS") ? "Chromebook"
			: ua.Contains("Linux") ? "Linux"
			: null;

		return device is null ? browser : $"{browser} on {device}";
	}
}
