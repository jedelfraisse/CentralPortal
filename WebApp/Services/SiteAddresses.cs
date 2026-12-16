using System.Reflection;
using Microsoft.AspNetCore.Components;
using SiteEngine.Tools;

namespace WebApp.Services;

// The first part of every address the app already uses ("login", "admin",
// "events"), so a menu section a group adds can't take one. Read once from
// the pages' @page routes (this app's and every tool's), plus the endpoints
// and folders Program.cs and the web root serve. Singleton.
public sealed class SiteAddresses
{
	private static readonly string[] Served =
	[
		"api", "auth", "go", "health", "maintenance", "uploads", "images", "fonts", "lib",
		"_content", "_framework", "_blazor", "favicon.ico", "robots.txt",
	];

	private readonly HashSet<string> _taken;

	public SiteAddresses(ToolRegistry registry)
	{
		var assemblies = registry.Assemblies.Append(typeof(SiteAddresses).Assembly);
		_taken = new HashSet<string>(Served, StringComparer.OrdinalIgnoreCase);
		foreach (var assembly in assemblies)
			foreach (var type in assembly.GetTypes())
				foreach (var route in type.GetCustomAttributes<RouteAttribute>())
				{
					var first = route.Template.Trim('/').Split('/')[0];
					if (first.Length > 0 && !first.StartsWith('{'))
						_taken.Add(first);
				}
	}

	// Sections of pages are served by one page with a {slug} route, so they
	// never appear here; the built-in ones (news, calendar) do, and keep them.
	public bool IsTaken(string slug) => _taken.Contains(slug);
}
