using Microsoft.AspNetCore.Components;

namespace WebApp.Services;

// Where tool text is edited and copied from (md/Tools-HowTo.md): live,
// https://centralportal.org unless ToolSync:SourceUrl says otherwise.
public static class LiveSource
{
	public const string DefaultUrl = "https://centralportal.org";

	public static string Url(IConfiguration config) =>
		string.IsNullOrWhiteSpace(config["ToolSync:SourceUrl"]) ? DefaultUrl : config["ToolSync:SourceUrl"]!.Trim().TrimEnd('/');

	// Whether this site is live itself, and live's host name.
	public static (bool IsLive, string Host) Check(IConfiguration config, NavigationManager nav)
	{
		var host = new Uri(Url(config)).Host;
		var here = new Uri(nav.Uri).Host;
		return (string.Equals(host, here, StringComparison.OrdinalIgnoreCase)
			|| string.Equals("www." + host, here, StringComparison.OrdinalIgnoreCase), host);
	}
}
