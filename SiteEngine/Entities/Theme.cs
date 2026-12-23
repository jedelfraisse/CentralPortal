using SiteEngine.Enums;

namespace SiteEngine.Entities;

// A theme: how a layout looks (md/GroupsAndBusinesses.md section 3). Stored in
// the database, not in the code, so new looks need no release. Imported from
// a zip and exported back to one at Global Admin → Branding → Themes
// (ThemeService); each import is a new ThemeVersion and the old ones stay, so
// a bad import can be undone. Edited on live, copied to dev and stage with
// Copy from live, matched by Key. A theme carries CSS, fonts, pictures and
// settings, never HTML or script.
public class Theme
{
	public Guid Id { get; set; } = Guid.NewGuid();

	// From theme.json: lower case letters, digits and hyphens ("garage-classic").
	// Never changes; sites (Site.ThemeKey) and types (DefaultThemeKey) name it.
	public string Key { get; set; } = string.Empty;

	// Copied from the current version's theme.json, for lists.
	public string Name { get; set; } = string.Empty;
	public string? Description { get; set; }
	public string Layout { get; set; } = SiteLayouts.Community;

	// Type keys it suits, comma separated; empty: any type.
	public string Suits { get; set; } = string.Empty;

	// Who can pick it: one of ReleaseStatus.All, and Shown. Groups see only
	// shown Preview or Available themes.
	public string Status { get; set; } = ReleaseStatus.Concept;
	public bool IsVisible { get; set; }

	// The version sites use.
	public Guid? CurrentVersionId { get; set; }

	public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
	public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

	public List<ThemeVersion> Versions { get; set; } = [];

	public IReadOnlyList<string> SuitedTypeKeys() =>
		Suits.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

	public bool IsFor(string? typeKey) => SuitedTypeKeys().Count == 0 || (typeKey is not null && SuitedTypeKeys().Contains(typeKey));

	// Offered to groups (not only to Global Admins).
	public bool IsOffered => IsVisible && Status is ReleaseStatus.Available or ReleaseStatus.Preview;
}

// One import of a theme: its theme.json and its files.
public class ThemeVersion
{
	public Guid Id { get; set; } = Guid.NewGuid();

	public Guid ThemeId { get; set; }
	public Theme Theme { get; set; } = null!;

	// 1, 2, 3...: also the ?v= on the theme's stylesheet, so browsers fetch a new one.
	public int Number { get; set; }

	// theme.json as imported.
	public string ManifestJson { get; set; } = "{}";

	// SHA-256 of every file's path and bytes: the same theme imported twice
	// (or copied from live again) isn't a new version.
	public string ContentHash { get; set; } = string.Empty;

	public DateTimeOffset ImportedAtUtc { get; set; } = DateTimeOffset.UtcNow;

	public List<ThemeFile> Files { get; set; } = [];
}

// One file of a theme version, served at /themes/{key}/{path}.
public class ThemeFile
{
	public Guid Id { get; set; } = Guid.NewGuid();

	public Guid ThemeVersionId { get; set; }
	public ThemeVersion ThemeVersion { get; set; } = null!;

	// "theme.css", "fonts/Inter.woff2", "images/hero.jpg".
	public string Path { get; set; } = string.Empty;
	public string ContentType { get; set; } = string.Empty;
	public byte[] Bytes { get; set; } = [];
}
