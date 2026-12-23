using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SiteEngine.Data;
using SiteEngine.Entities;
using SiteEngine.Enums;

namespace WebApp.Services;

// theme.json, read (md/GroupsAndBusinesses.md section 3).
public sealed record ThemeManifest
{
	public string Key { get; init; } = string.Empty;
	public string Name { get; init; } = string.Empty;
	public string? Description { get; init; }
	public string Layout { get; init; } = string.Empty;
	public List<string> Suits { get; init; } = [];
	public ThemeColors? Colors { get; init; }

	// A picture in images/ for heroes that show a photo.
	public string? HeroImage { get; init; }

	public Dictionary<string, string> Options { get; init; } = [];

	public sealed record ThemeColors(string? Main, string? Accent);
}

// A site's theme as pages use it: which version (for ?v=), its settings and
// whether it has a stylesheet.
public sealed record ActiveTheme(string Key, int Version, ThemeManifest Manifest, bool HasCss)
{
	public string CssHref => $"/themes/{Key}/theme.css?v={Version}";
	public string? HeroImageHref => Manifest.HeroImage is null ? null : $"/themes/{Key}/{Manifest.HeroImage}?v={Version}";
}

public sealed record ThemeImportResult(bool Success, string Message, IReadOnlyList<string> Problems, Theme? Theme = null)
{
	public static ThemeImportResult Failed(params string[] problems) =>
		new(false, "The theme wasn't imported. Fix these and import it again:", problems);
}

public sealed record ThemeVersionRow(Guid Id, int Number, DateTimeOffset ImportedAtUtc, int FileCount, long Bytes);

public sealed record ThemeRow(Theme Theme, int? CurrentNumber, IReadOnlyList<ThemeVersionRow> Versions, int SitesUsing, int TypesUsing);

// One theme as Copy from live moves it: its listing and its current files.
public sealed record ThemePackage
{
	public string Key { get; init; } = string.Empty;
	public string Name { get; init; } = string.Empty;
	public string Status { get; init; } = ReleaseStatus.Concept;
	public bool IsVisible { get; init; }
	public string ContentHash { get; init; } = string.Empty;
	public List<PackageFile> Files { get; init; } = [];

	public sealed record PackageFile(string Path, string Base64);
}

// Themes: imported from a zip and exported to one at Global Admin → Branding →
// Themes, served at /themes/{key}/{path}, picked by groups on Site admin →
// Branding → Look. Each import is a new version; the old ones stay.
// Checked on import so a theme can't break a page, load anything from
// another company (the /privacy promise) or carry script.
public partial class ThemeService(IDbContextFactory<AppDbContext> dbFactory, IMemoryCache cache)
{
	public const long MaxZipBytes = 20 * 1024 * 1024;
	public const long MaxFileBytes = 5 * 1024 * 1024;
	public const long MaxThemeBytes = 25 * 1024 * 1024;
	public const int MaxFiles = 80;

	public static readonly IReadOnlyDictionary<string, string> ContentTypes = new Dictionary<string, string>
	{
		[".json"] = "application/json",
		[".css"] = "text/css",
		[".png"] = "image/png",
		[".jpg"] = "image/jpeg",
		[".jpeg"] = "image/jpeg",
		[".webp"] = "image/webp",
		[".gif"] = "image/gif",
		[".woff2"] = "font/woff2",
		[".woff"] = "font/woff",
	};

	public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
	{
		ReadCommentHandling = JsonCommentHandling.Skip,
		AllowTrailingCommas = true,
		WriteIndented = true,
	};

	[GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
	private static partial Regex KeyPattern();

	[GeneratedRegex("^#([0-9a-fA-F]{3}|[0-9a-fA-F]{6})$")]
	private static partial Regex ColorPattern();

	// theme.json, theme.css and preview.* at the top; fonts/ and images/ one level down.
	[GeneratedRegex(@"^(theme\.json|theme\.css|preview\.(png|jpg|jpeg|webp)|fonts/[A-Za-z0-9_-][A-Za-z0-9._-]*\.(woff2|woff)|images/[A-Za-z0-9_-][A-Za-z0-9._-]*\.(png|jpg|jpeg|webp|gif))$")]
	private static partial Regex PathPattern();

	[GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
	private static partial Regex CssComment();

	[GeneratedRegex(@"url\(\s*(?<q>['""]?)(?<u>[^'"")]*)\k<q>\s*\)", RegexOptions.IgnoreCase)]
	private static partial Regex CssUrl();

	[GeneratedRegex(@"['""](?<s>[^'""]*)['""]")]
	private static partial Regex CssString();

	// ------------------------------------------------------------------
	// Reading and checking
	// ------------------------------------------------------------------

	// The zip's files by path. A zip of the theme's folder (garage-classic/theme.json)
	// is read as if its files were at the top. Mac and Windows extras are skipped.
	public static (Dictionary<string, byte[]> Files, List<string> Problems) ReadZip(Stream zip)
	{
		var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
		var problems = new List<string>();
		ZipArchive archive;
		try { archive = new ZipArchive(zip, ZipArchiveMode.Read, leaveOpen: true); }
		catch (InvalidDataException) { return (files, ["That isn't a zip file."]); }

		using (archive)
		{
			var entries = archive.Entries
				.Where(e => !e.FullName.EndsWith('/') && !e.FullName.StartsWith("__MACOSX/") &&
					!e.Name.Equals(".DS_Store", StringComparison.Ordinal) && !e.Name.Equals("Thumbs.db", StringComparison.OrdinalIgnoreCase))
				.ToList();
			if (entries.Count > MaxFiles)
				return (files, [$"A theme can have at most {MaxFiles} files; this zip has {entries.Count}."]);

			var names = entries.Select(e => e.FullName.Replace('\\', '/')).ToList();
			var prefix = "";
			if (!names.Contains("theme.json") && names.Count > 0 && names[0].Contains('/'))
			{
				var top = names[0][..(names[0].IndexOf('/') + 1)];
				if (names.All(n => n.StartsWith(top, StringComparison.Ordinal)))
					prefix = top;
			}

			long total = 0;
			foreach (var entry in entries)
			{
				var path = entry.FullName.Replace('\\', '/')[prefix.Length..];
				if (entry.Length > MaxFileBytes)
				{
					problems.Add($"{path} is larger than {MaxFileBytes / 1024 / 1024} MB.");
					continue;
				}
				// Read no more than the limit, whatever the zip claims.
				using var stream = entry.Open();
				using var buffer = new MemoryStream();
				var chunk = new byte[81920];
				int read;
				while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
				{
					buffer.Write(chunk, 0, read);
					if (buffer.Length > MaxFileBytes)
						break;
				}
				if (buffer.Length > MaxFileBytes)
				{
					problems.Add($"{path} is larger than {MaxFileBytes / 1024 / 1024} MB.");
					continue;
				}
				total += buffer.Length;
				if (total > MaxThemeBytes)
					return (files, [$"The theme's files add up to more than {MaxThemeBytes / 1024 / 1024} MB."]);
				files[path] = buffer.ToArray();
			}
		}
		return (files, problems);
	}

	// Checks a theme's files; returns theme.json read, and every problem found.
	public static (ThemeManifest? Manifest, List<string> Problems) Check(IReadOnlyDictionary<string, byte[]> files)
	{
		var problems = new List<string>();
		foreach (var path in files.Keys.Order())
			if (!PathPattern().IsMatch(path))
				problems.Add($"{path}: not allowed. A theme has theme.json, theme.css and preview.png at the top, fonts in fonts/ (.woff2, .woff) and pictures in images/ (.png, .jpg, .webp, .gif). No HTML, script or SVG.");

		if (!files.TryGetValue("theme.json", out var json))
		{
			problems.Add("theme.json is missing.");
			return (null, problems);
		}

		ThemeManifest? manifest;
		try { manifest = JsonSerializer.Deserialize<ThemeManifest>(json, Json); }
		catch (JsonException ex)
		{
			problems.Add($"theme.json isn't valid JSON: {ex.Message}");
			return (null, problems);
		}
		if (manifest is null)
		{
			problems.Add("theme.json is empty.");
			return (null, problems);
		}

		if (!KeyPattern().IsMatch(manifest.Key) || manifest.Key.Length > 60)
			problems.Add("theme.json: \"key\" must be lower-case letters, digits and hyphens (like garage-classic), 60 or fewer.");
		if (string.IsNullOrWhiteSpace(manifest.Name) || manifest.Name.Trim().Length > 100)
			problems.Add("theme.json: \"name\" is needed, 100 characters or fewer.");
		if (manifest.Description?.Length > 500)
			problems.Add("theme.json: \"description\" must be 500 characters or fewer.");
		if (!SiteLayouts.IsKnown(manifest.Layout))
			problems.Add($"theme.json: \"layout\" must be one of {string.Join(", ", SiteLayouts.All.Select(l => l.Key))}.");
		else if (LayoutOptions.Check(manifest.Layout, manifest.Options) is { } optionProblem)
			problems.Add($"theme.json: {optionProblem}");
		foreach (var type in manifest.Suits.Where(t => !OrganizationType.IsValidKey(t)))
			problems.Add($"theme.json: \"{type}\" in \"suits\" isn't an Organization Type key (letters and digits, like AutoRepairShop).");
		if (string.Join(",", manifest.Suits).Length > 500)
			problems.Add("theme.json: \"suits\" is too long.");
		foreach (var color in new[] { manifest.Colors?.Main, manifest.Colors?.Accent }.Where(c => c is not null && !ColorPattern().IsMatch(c)))
			problems.Add($"theme.json: color \"{color}\" must look like #1f3a5f.");
		if (manifest.HeroImage is { } hero && (!hero.StartsWith("images/", StringComparison.Ordinal) || !files.ContainsKey(hero)))
			problems.Add($"theme.json: \"heroImage\" must be a picture in images/ that's in the zip ({hero} isn't).");

		if (files.TryGetValue("theme.css", out var css))
			problems.AddRange(CheckCss(Encoding.UTF8.GetString(css), files));

		return (problems.Count == 0 ? manifest : null, problems);
	}

	// The stylesheet may only use the theme's own files: no @import, no
	// url() or string pointing outside the theme, nothing that runs code.
	public static IEnumerable<string> CheckCss(string css, IReadOnlyDictionary<string, byte[]> files)
	{
		css = CssComment().Replace(css, " ");
		if (css.Contains("@import", StringComparison.OrdinalIgnoreCase))
			yield return "theme.css: @import isn't allowed. Put everything in theme.css.";
		foreach (var banned in new[] { "expression(", "behavior:", "-moz-binding", "javascript:" })
			if (css.Contains(banned, StringComparison.OrdinalIgnoreCase))
				yield return $"theme.css: \"{banned}\" isn't allowed.";

		var urls = CssUrl().Matches(css).Select(m => m.Groups["u"].Value.Trim()).ToList();
		foreach (var url in urls.Distinct())
		{
			if (url.StartsWith("data:", StringComparison.OrdinalIgnoreCase) || url.StartsWith('#'))
				continue;
			var path = url.Split('?', '#')[0];
			if (url.Contains("//") || url.Contains(':') || path.StartsWith('/') || path.Contains(".."))
				yield return $"theme.css: url({url}) points outside the theme. Use the theme's own files, like url(fonts/Inter.woff2).";
			else if (!files.ContainsKey(path))
				yield return $"theme.css: url({url}) names a file that isn't in the zip.";
		}
		// Strings outside url() (image-set, @font-face src) mustn't name another site either.
		foreach (var s in CssString().Matches(CssUrl().Replace(css, "")).Select(m => m.Groups["s"].Value))
			if (s.Contains("//") || s.StartsWith("http", StringComparison.OrdinalIgnoreCase))
				yield return $"theme.css: \"{s}\" points outside the theme.";
	}

	public static string HashOf(IReadOnlyDictionary<string, byte[]> files)
	{
		using var sha = SHA256.Create();
		foreach (var (path, bytes) in files.OrderBy(f => f.Key, StringComparer.Ordinal))
		{
			var name = Encoding.UTF8.GetBytes(path + "\0");
			sha.TransformBlock(name, 0, name.Length, null, 0);
			sha.TransformBlock(bytes, 0, bytes.Length, null, 0);
		}
		sha.TransformFinalBlock([], 0, 0);
		return Convert.ToHexString(sha.Hash!).ToLowerInvariant();
	}

	public static string ContentTypeOf(string path) =>
		ContentTypes.GetValueOrDefault(Path.GetExtension(path).ToLowerInvariant(), "application/octet-stream");

	// ------------------------------------------------------------------
	// Import, versions, export
	// ------------------------------------------------------------------

	public async Task<ThemeImportResult> ImportZipAsync(Stream zip, CancellationToken ct = default)
	{
		var (files, problems) = ReadZip(zip);
		if (problems.Count > 0)
			return ThemeImportResult.Failed([.. problems]);
		return await ImportFilesAsync(files, ct);
	}

	// A new theme starts as a hidden Concept. Importing a theme whose key
	// exists makes a new current version and keeps the old ones; the same
	// files again change nothing. A theme's layout never changes (sites
	// chose it for that layout): a new layout is a new theme.
	public async Task<ThemeImportResult> ImportFilesAsync(IReadOnlyDictionary<string, byte[]> files, CancellationToken ct = default)
	{
		var (manifest, problems) = Check(files);
		if (manifest is null)
			return ThemeImportResult.Failed([.. problems]);

		var hash = HashOf(files);
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var theme = await db.Themes.FirstOrDefaultAsync(t => t.Key == manifest.Key, ct);
		var number = 1;
		if (theme is not null)
		{
			if (theme.Layout != manifest.Layout)
				return ThemeImportResult.Failed($"{theme.Name} is a {theme.Layout} theme, and sites chose it for that layout. For {manifest.Layout}, give it a new key.");
			var current = await db.ThemeVersions.AsNoTracking().FirstOrDefaultAsync(v => v.Id == theme.CurrentVersionId, ct);
			if (current?.ContentHash == hash)
				return new ThemeImportResult(true, $"{theme.Name} is already exactly this (version {current.Number}). Nothing changed.", [], theme);
			number = await db.ThemeVersions.Where(v => v.ThemeId == theme.Id).MaxAsync(v => (int?)v.Number, ct) + 1 ?? 1;
		}
		else
		{
			theme = new Theme { Key = manifest.Key };
			db.Themes.Add(theme);
		}

		var version = new ThemeVersion
		{
			Theme = theme, Number = number, ContentHash = hash,
			ManifestJson = Encoding.UTF8.GetString(files["theme.json"]),
			Files = files.Select(f => new ThemeFile { Path = f.Key, ContentType = ContentTypeOf(f.Key), Bytes = f.Value }).ToList(),
		};
		db.ThemeVersions.Add(version);
		theme.CurrentVersionId = version.Id;
		theme.Name = manifest.Name.Trim();
		theme.Description = string.IsNullOrWhiteSpace(manifest.Description) ? null : manifest.Description.Trim();
		theme.Layout = manifest.Layout;
		theme.Suits = string.Join(",", manifest.Suits.Distinct());
		theme.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(ct);
		Forget(theme.Key);

		return new ThemeImportResult(true, number == 1
			? $"Imported {theme.Name}. It's hidden until you show it and set its status to Preview or Available."
			: $"Imported {theme.Name} as version {number}. Sites using it have it now.", [], theme);
	}

	// Go back (or forward) to another version.
	public async Task<string?> UseVersionAsync(Guid themeId, Guid versionId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var theme = await db.Themes.FirstOrDefaultAsync(t => t.Id == themeId, ct);
		if (theme is null)
			return "Theme not found.";
		var version = await db.ThemeVersions.AsNoTracking().FirstOrDefaultAsync(v => v.Id == versionId && v.ThemeId == themeId, ct);
		if (version is null)
			return "That version no longer exists.";
		var manifest = Read(version.ManifestJson);
		theme.CurrentVersionId = version.Id;
		if (manifest is not null)
		{
			theme.Name = manifest.Name.Trim();
			theme.Description = string.IsNullOrWhiteSpace(manifest.Description) ? null : manifest.Description.Trim();
			theme.Suits = string.Join(",", manifest.Suits.Distinct());
		}
		theme.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(ct);
		Forget(theme.Key);
		return null;
	}

	public async Task<string?> UpdateListingAsync(Guid themeId, string status, bool isVisible, CancellationToken ct = default)
	{
		if (!ReleaseStatus.All.Contains(status))
			return "Pick a status.";
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var theme = await db.Themes.FirstOrDefaultAsync(t => t.Id == themeId, ct);
		if (theme is null)
			return "Theme not found.";
		theme.Status = status;
		theme.IsVisible = isVisible;
		theme.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(ct);
		Forget(theme.Key);
		return null;
	}

	// Only a theme no site or type uses; others are retired instead.
	public async Task<string?> DeleteAsync(Guid themeId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var theme = await db.Themes.FirstOrDefaultAsync(t => t.Id == themeId, ct);
		if (theme is null)
			return null;
		if (await db.Sites.AnyAsync(s => s.ThemeKey == theme.Key, ct) || await db.OrganizationTypes.AnyAsync(t => t.DefaultThemeKey == theme.Key, ct))
			return $"{theme.Name} is in use. Set its status to Retired instead, so no one else picks it.";
		db.Themes.Remove(theme);
		await db.SaveChangesAsync(ct);
		Forget(theme.Key);
		return null;
	}

	// The zip of a version (the current one by default), in the import format.
	public async Task<(string FileName, byte[] Zip)?> ExportAsync(Guid themeId, Guid? versionId = null, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var theme = await db.Themes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == themeId, ct);
		var id = versionId ?? theme?.CurrentVersionId;
		if (theme is null || id is null)
			return null;
		var version = await db.ThemeVersions.AsNoTracking().Include(v => v.Files).FirstOrDefaultAsync(v => v.Id == id && v.ThemeId == themeId, ct);
		if (version is null)
			return null;
		using var buffer = new MemoryStream();
		using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
			foreach (var file in version.Files.OrderBy(f => f.Path, StringComparer.Ordinal))
			{
				var entry = zip.CreateEntry(file.Path, CompressionLevel.Optimal);
				await using var stream = entry.Open();
				await stream.WriteAsync(file.Bytes, ct);
			}
		return ($"{theme.Key}-v{version.Number}.zip", buffer.ToArray());
	}

	public async Task<List<ThemeRow>> ListAsync(CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var themes = await db.Themes.AsNoTracking().OrderBy(t => t.Layout).ThenBy(t => t.Name).ToListAsync(ct);
		var versions = await db.ThemeVersions.AsNoTracking()
			.Select(v => new { v.ThemeId, Row = new ThemeVersionRow(v.Id, v.Number, v.ImportedAtUtc, v.Files.Count, v.Files.Sum(f => (long)f.Bytes.Length)) })
			.ToListAsync(ct);
		var sites = await db.Sites.Where(s => s.ThemeKey != null).GroupBy(s => s.ThemeKey!).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
		var types = await db.OrganizationTypes.Where(t => t.DefaultThemeKey != null).GroupBy(t => t.DefaultThemeKey!).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
		return themes.Select(t => new ThemeRow(t,
			versions.FirstOrDefault(v => v.Row.Id == t.CurrentVersionId)?.Row.Number,
			versions.Where(v => v.ThemeId == t.Id).Select(v => v.Row).OrderByDescending(v => v.Number).ToList(),
			sites.FirstOrDefault(s => s.Key == t.Key)?.Count ?? 0,
			types.FirstOrDefault(s => s.Key == t.Key)?.Count ?? 0)).ToList();
	}

	// ------------------------------------------------------------------
	// Pages
	// ------------------------------------------------------------------

	public static ThemeManifest? Read(string json)
	{
		try { return JsonSerializer.Deserialize<ThemeManifest>(json, Json); }
		catch (JsonException) { return null; }
	}

	private static string CacheKey(string key) => "theme-active:" + key;

	private void Forget(string key) => cache.Remove(CacheKey(key));

	// The theme a site shows: none when it's missing, retired, or for
	// another layout. Cached a minute; changes here clear it at once.
	public async Task<ActiveTheme?> GetActiveAsync(string? key, string? layout, CancellationToken ct = default)
	{
		if (string.IsNullOrWhiteSpace(key))
			return null;
		var active = await cache.GetOrCreateAsync(CacheKey(key), async entry =>
		{
			entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1);
			await using var db = await dbFactory.CreateDbContextAsync(ct);
			var theme = await db.Themes.AsNoTracking().FirstOrDefaultAsync(t => t.Key == key, ct);
			if (theme?.CurrentVersionId is null || theme.Status == ReleaseStatus.Retired)
				return null;
			var version = await db.ThemeVersions.AsNoTracking()
				.Where(v => v.Id == theme.CurrentVersionId)
				.Select(v => new { v.Number, v.ManifestJson, HasCss = v.Files.Any(f => f.Path == "theme.css") })
				.FirstOrDefaultAsync(ct);
			return version is null || Read(version.ManifestJson) is not { } manifest
				? null
				: new ActiveTheme(theme.Key, version.Number, manifest, version.HasCss);
		});
		return active is not null && active.Manifest.Layout == SiteLayouts.Resolve(layout) ? active : null;
	}

	// A file of a theme's current version, for /themes/{key}/{path}.
	public async Task<(byte[] Bytes, string ContentType, int Version)?> GetFileAsync(string key, string path, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var file = await db.ThemeFiles.AsNoTracking()
			.Where(f => f.Path == path && f.ThemeVersion.Theme.Key == key && f.ThemeVersionId == f.ThemeVersion.Theme.CurrentVersionId)
			.Select(f => new { f.Bytes, f.ContentType, f.ThemeVersion.Number })
			.FirstOrDefaultAsync(ct);
		return file is null ? null : (file.Bytes, file.ContentType, file.Number);
	}

	// The themes a group of this type may pick for this layout.
	public async Task<List<Theme>> OfferedAsync(string? layout, string? typeKey, CancellationToken ct = default)
	{
		var resolved = SiteLayouts.Resolve(layout);
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var themes = await db.Themes.AsNoTracking()
			.Where(t => t.Layout == resolved && t.IsVisible && (t.Status == ReleaseStatus.Available || t.Status == ReleaseStatus.Preview))
			.OrderBy(t => t.Name)
			.ToListAsync(ct);
		return themes.Where(t => t.IsFor(typeKey)).ToList();
	}

	// The themes this site's group may pick for a layout, plus the one the
	// site has now if it's for that layout (so it still shows once it's no
	// longer offered).
	public async Task<List<Theme>> OfferedForSiteAsync(Guid siteId, string? layout, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var typeKey = await db.Organizations.Where(o => o.SiteId == siteId).Select(o => o.OrganizationType.Key).FirstOrDefaultAsync(ct);
		var current = await db.Sites.Where(s => s.Id == siteId).Select(s => s.ThemeKey).FirstOrDefaultAsync(ct);
		var themes = await OfferedAsync(layout, typeKey, ct);
		if (current is not null && themes.All(t => t.Key != current))
		{
			var mine = await db.Themes.AsNoTracking().FirstOrDefaultAsync(t => t.Key == current && t.Layout == SiteLayouts.Resolve(layout) && t.Status != ReleaseStatus.Retired, ct);
			if (mine is not null)
				themes.Insert(0, mine);
		}
		return themes;
	}

	// Every theme for a layout, for Global Admin choices (a type's default).
	public async Task<List<Theme>> AllForLayoutAsync(string? layout, CancellationToken ct = default)
	{
		var resolved = SiteLayouts.Resolve(layout);
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		return await db.Themes.AsNoTracking().Where(t => t.Layout == resolved && t.Status != ReleaseStatus.Retired).OrderBy(t => t.Name).ToListAsync(ct);
	}

	// ------------------------------------------------------------------
	// Copy from live
	// ------------------------------------------------------------------

	// Shown themes, or every one for a caller with the shared ToolSync:Token.
	public async Task<List<ThemePackage>> ExportPackagesAsync(bool includeHidden, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var themes = await db.Themes.AsNoTracking().Where(t => includeHidden || t.IsVisible).OrderBy(t => t.Key).ToListAsync(ct);
		var packages = new List<ThemePackage>();
		foreach (var theme in themes.Where(t => t.CurrentVersionId is not null))
		{
			var version = await db.ThemeVersions.AsNoTracking().Include(v => v.Files).FirstAsync(v => v.Id == theme.CurrentVersionId, ct);
			packages.Add(new ThemePackage
			{
				Key = theme.Key, Name = theme.Name, Status = theme.Status, IsVisible = theme.IsVisible, ContentHash = version.ContentHash,
				Files = version.Files.OrderBy(f => f.Path, StringComparer.Ordinal).Select(f => new ThemePackage.PackageFile(f.Path, Convert.ToBase64String(f.Bytes))).ToList(),
			});
		}
		return packages;
	}

	public sealed record SyncChange(string Key, string Name, bool IsNew, string Detail);

	public async Task<List<SyncChange>> PreviewAsync(IReadOnlyList<ThemePackage> remote, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var here = await db.Themes.AsNoTracking().ToListAsync(ct);
		var hashes = await db.ThemeVersions.AsNoTracking().Where(v => here.Select(t => t.CurrentVersionId).Contains(v.Id))
			.ToDictionaryAsync(v => v.ThemeId, v => v.ContentHash, ct);
		var changes = new List<SyncChange>();
		foreach (var package in remote)
		{
			var theme = here.FirstOrDefault(t => t.Key == package.Key);
			if (theme is null)
				changes.Add(new(package.Key, package.Name, true, "new theme"));
			else
			{
				var details = new List<string>();
				if (hashes.GetValueOrDefault(theme.Id) != package.ContentHash)
					details.Add("new version");
				if (theme.Status != package.Status)
					details.Add($"status {package.Status}");
				if (theme.IsVisible != package.IsVisible)
					details.Add(package.IsVisible ? "shown" : "hidden");
				if (details.Count > 0)
					changes.Add(new(package.Key, package.Name, false, string.Join("; ", details)));
			}
		}
		return changes;
	}

	// Adds and updates; never deletes. Returns the problems with any theme
	// that couldn't be copied.
	public async Task<List<string>> ApplyAsync(IReadOnlyList<ThemePackage> remote, CancellationToken ct = default)
	{
		var problems = new List<string>();
		foreach (var package in remote)
		{
			Dictionary<string, byte[]> files;
			try { files = package.Files.ToDictionary(f => f.Path, f => Convert.FromBase64String(f.Base64), StringComparer.Ordinal); }
			catch (FormatException) { problems.Add($"{package.Name}: its files didn't arrive whole."); continue; }

			var result = await ImportFilesAsync(files, ct);
			if (!result.Success || result.Theme is null)
			{
				problems.Add($"{package.Name}: {string.Join(" ", result.Problems)}");
				continue;
			}
			await UpdateListingAsync(result.Theme.Id, ReleaseStatus.Normalize(package.Status), package.IsVisible, ct);
		}
		return problems;
	}

	public static async Task<List<ThemePackage>> FetchAsync(HttpClient http, string sourceUrl, string? token, CancellationToken ct = default)
	{
		using var request = new HttpRequestMessage(HttpMethod.Get, sourceUrl.TrimEnd('/') + "/api/themes/export");
		if (!string.IsNullOrEmpty(token))
			request.Headers.Add(ToolListingService.ExportTokenHeader, token);
		using var response = await http.SendAsync(request, ct);
		response.EnsureSuccessStatusCode();
		await using var stream = await response.Content.ReadAsStreamAsync(ct);
		return await JsonSerializer.DeserializeAsync<List<ThemePackage>>(stream, Json, ct) ?? [];
	}
}
