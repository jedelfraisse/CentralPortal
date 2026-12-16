using System.Globalization;

namespace SiteEngine.Entities;

// A group picks two colors for its site (Site admin → Branding → Colors);
// the rest of the theme is worked out from them, so a site can't become
// unreadable. The main color is dark: the menu, the footer and titles, with
// white text on it. The accent marks the page you're on, the title band's
// line and tint, highlights and icon tiles (white icons on it). Global
// Admin still sets every color one by one (Sites → a site).
public static class SiteColors
{
	// White text on the main color: WCAG AA for normal text.
	public const double MainMinContrast = 4.5;

	// White icons and the active-item line on the accent: WCAG AA for graphics and large text.
	public const double AccentMinContrast = 3.0;

	// Every theme color a site stores, from the two picked.
	public sealed record Palette(string Primary, string Accent, string TopBar,
		string Footer1, string Footer2, string Footer3, string Footer4);

	// Shades darkening toward the bottom of the page, like the default theme.
	public static Palette From(string main, string accent)
	{
		main = Normalize(main) ?? throw new ArgumentException("Not a color.", nameof(main));
		accent = Normalize(accent) ?? throw new ArgumentException("Not a color.", nameof(accent));
		return new Palette(main, accent, Shade(main, 0.55), main, Shade(main, 0.82), Shade(main, 0.62), Shade(main, 0.42));
	}

	// "#1f3a5f", "1F3A5F" or "#13a" -> "#1F3A5F"; anything else -> null.
	public static string? Normalize(string? hex)
	{
		if (string.IsNullOrWhiteSpace(hex))
			return null;
		var h = hex.Trim().TrimStart('#');
		if (h.Length == 3)
			h = string.Concat(h.Select(c => $"{c}{c}"));
		return h.Length == 6 && int.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _)
			? "#" + h.ToUpperInvariant()
			: null;
	}

	// How well white reads on this color (1 to 21).
	public static double ContrastWithWhite(string hex) => 1.05 / (Luminance(hex) + 0.05);

	// The color mixed toward black: 1 keeps it, 0 is black.
	public static string Shade(string hex, double keep)
	{
		var (r, g, b) = Rgb(hex);
		int Mix(int c) => (int)Math.Round(Math.Clamp(c * keep, 0, 255));
		return $"#{Mix(r):X2}{Mix(g):X2}{Mix(b):X2}";
	}

	// The closest darker shade white reads well on: the suggestion when a
	// picked color is too light.
	public static string DarkenUntil(string hex, double minContrast)
	{
		hex = Normalize(hex) ?? SiteThemeDefaults.PrimaryColor;
		for (var keep = 1.0; keep > 0; keep -= 0.02)
		{
			var shade = Shade(hex, keep);
			if (ContrastWithWhite(shade) >= minContrast)
				return shade;
		}
		return "#000000";
	}

	// Null when fine, else what's wrong and a darker color that would work.
	public static string? CheckMain(string main) =>
		ContrastWithWhite(main) >= MainMinContrast
			? null
			: $"The main color is too light for the white menu text. Try {DarkenUntil(main, MainMinContrast)} or darker.";

	public static string? CheckAccent(string accent) =>
		ContrastWithWhite(accent) >= AccentMinContrast
			? null
			: $"The accent is too light for white icons on it. Try {DarkenUntil(accent, AccentMinContrast)} or darker.";

	private static (int R, int G, int B) Rgb(string hex)
	{
		var h = (Normalize(hex) ?? "#000000")[1..];
		return (Convert.ToInt32(h[..2], 16), Convert.ToInt32(h[2..4], 16), Convert.ToInt32(h[4..], 16));
	}

	// Relative luminance (WCAG 2).
	private static double Luminance(string hex)
	{
		var (r, g, b) = Rgb(hex);
		static double Channel(int c)
		{
			var v = c / 255.0;
			return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
		}
		return 0.2126 * Channel(r) + 0.7152 * Channel(g) + 0.0722 * Channel(b);
	}
}
