namespace WebApp.Services;

// Prevents an attacker-controlled returnUrl query parameter from being used
// for an open redirect — only same-origin, root-relative paths are allowed.
// Shared by every place that redirects to a caller-supplied returnUrl
// (passwordless sign-in completion, profile completion).
public static class LocalUrlGuard
{
	public static bool IsLocalUrl(string? url) =>
		!string.IsNullOrWhiteSpace(url) &&
		url.StartsWith('/') &&
		!url.StartsWith("//") &&
		!url.StartsWith("/\\");

	// Where to go after signing in. A page that sent the person to log in
	// (returnUrl) wins. Otherwise, on the Portal, the Dashboard: the Portal's
	// home page is mostly about Central Portal, and the Dashboard is where a
	// signed-in person's groups, roles and (for Global Admins) Global Admin
	// are. On a group's own site, its home page.
	public static string SignInLanding(string? returnUrl, bool onPortal)
	{
		if (IsLocalUrl(returnUrl) && returnUrl != "/")
			return returnUrl!;
		return onPortal ? "/dashboard" : "/";
	}
}
