using System.Text.Json;
using SiteEngine.Entities;

namespace WebApp.Services;

// How a site looks right now: its layout, its theme (if any) and every
// layout option's value (LayoutOptions.Resolve: the group's, else the theme's,
// else the default). OrganizationLayout works it out once per page and passes
// it down as a cascading value, so home pages arrange themselves by it.
public sealed record SiteLook(string Layout, ActiveTheme? Theme, IReadOnlyDictionary<string, string> Options)
{
	public string Option(string key) => Options.GetValueOrDefault(key) ?? string.Empty;

	public bool Is(string key, string value) => Option(key) == value;

	// The classes on the page's frame: the layout, the theme and the options
	// CSS arranges by (look-storefront theme-garage-classic menu-pills...).
	public string CssClasses => string.Join(' ',
		new[] { $"look-{Layout.ToLowerInvariant()}", Theme is null ? null : $"theme-{Theme.Key}" }
			.Concat(Options.Select(o => $"{o.Key}-{o.Value}"))
			.Where(c => c is not null));

	public static SiteLook For(Site site, ActiveTheme? theme)
	{
		var layout = SiteLayouts.Resolve(site.Layout);
		return new(layout, theme, LayoutOptions.Resolve(layout, theme?.Manifest.Options, ParseOptions(site.LayoutOptionsJson)));
	}

	public static Dictionary<string, string> ParseOptions(string? json)
	{
		if (string.IsNullOrWhiteSpace(json))
			return [];
		try { return JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? []; }
		catch (JsonException) { return []; }
	}
}
