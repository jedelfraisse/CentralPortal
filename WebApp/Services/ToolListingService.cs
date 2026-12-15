using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Entities;
using SiteEngine.Enums;
using SiteEngine.Tools;

namespace WebApp.Services;

// What visitors read about each tool (ToolListing rows), joined with the code
// that exists in this build (ToolRegistry). Edited on live in Global Admin →
// Tools; dev and stage copy from live. How-to: md/Tools-HowTo.md.
public class ToolListingService(IDbContextFactory<AppDbContext> dbFactory, ToolRegistry registry)
{
	// One tool as the site shows it. Its Status decides where it's listed;
	// IsBuilt (its code is in this build) is only checked against it
	// (CodeWarning). A tool with code but no row yet gets a placeholder from
	// its manifest (IsPlaceholder), seen only in Global Admin.
	public sealed record ToolCard(ToolListing Listing, RegisteredTool? Code, bool IsPlaceholder)
	{
		public bool IsBuilt => Code is not null;
		public string Slug => Listing.Key.ToLowerInvariant();
		public IEnumerable<string> ForTypes => Split(Listing.ForTypes, ',');
		public bool Suits(string typeKey) => !ForTypes.Any() || ForTypes.Contains(typeKey, StringComparer.OrdinalIgnoreCase);

		// Status and code disagree: a tool groups can use has no code here, or a
		// tool still on paper has code. Core parts (Website) have no tool project.
		public string? CodeWarning =>
			Listing.IsCore || IsPlaceholder ? null
			: !IsBuilt && ReleaseStatus.NeedsCode(Listing.Status) ? $"Marked {Listing.Status}, but its code isn't in this build."
			: IsBuilt && ReleaseStatus.IsOnPaper(Listing.Status) ? $"Its code is in this build, but it's marked {Listing.Status}."
			: null;
	}

	public async Task<List<ToolCard>> CatalogAsync(bool includeHidden, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var listings = await db.ToolListings.AsNoTracking().ToListAsync(ct);

		var cards = listings
			.Where(l => includeHidden || (l.IsVisible && ReleaseStatus.IsListed(l.Status)))
			.Select(l => new ToolCard(l, registry.Find(l.Key), false))
			.ToList();

		// Code with no row: Global Admin sees it from its manifest until someone
		// writes its text; the public never does.
		if (includeHidden)
			foreach (var tool in registry.Tools.Where(t => !listings.Any(l => string.Equals(l.Key, t.Name, StringComparison.OrdinalIgnoreCase))))
				cards.Add(new ToolCard(Placeholder(tool), tool, true));

		return cards.OrderBy(c => c.Listing.SortOrder).ThenBy(c => c.Listing.Name, StringComparer.OrdinalIgnoreCase).ToList();
	}

	// One tool's page. A Retired tool keeps its page (with a note); a hidden
	// one, or code with no text yet, only when includeHidden (Global Admins).
	public async Task<ToolCard?> FindAsync(string key, bool includeHidden, CancellationToken ct = default) =>
		(await CatalogAsync(includeHidden: true, ct)).FirstOrDefault(c =>
			string.Equals(c.Listing.Key, key, StringComparison.OrdinalIgnoreCase)
			&& (includeHidden || (c.Listing.IsVisible && !c.IsPlaceholder)));

	public async Task<ToolListing?> GetAsync(string key, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		return await db.ToolListings.AsNoTracking().FirstOrDefaultAsync(l => l.Key == key, ct);
	}

	// Adds (isNew) or updates a row. Returns an error message, or null when saved.
	public async Task<string?> SaveAsync(ToolListing input, bool isNew, CancellationToken ct = default)
	{
		input.Key = input.Key.Trim();
		if (input.Key.Length == 0 || !input.Key.All(char.IsAsciiLetterOrDigit))
			return "The key must be letters and digits only, e.g. Bingo or WeeklyUpdates.";
		if (string.IsNullOrWhiteSpace(input.Name))
			return "Give the tool a name.";
		if (string.IsNullOrWhiteSpace(input.Summary))
			return "Give the tool a one-line summary.";

		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var row = await db.ToolListings.FirstOrDefaultAsync(l => l.Key == input.Key, ct);
		if (isNew && row is not null)
			return $"A tool with the key {input.Key} already exists.";
		if (!isNew && row is null)
			return "That tool wasn't found.";

		if (row is null)
		{
			row = new ToolListing { Key = input.Key };
			db.ToolListings.Add(row);
		}
		Copy(input, row);
		row.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(ct);
		return null;
	}

	public async Task DeleteAsync(string key, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		await db.ToolListings.Where(l => l.Key == key).ExecuteDeleteAsync(ct);
	}

	// ------------------------------------------------------------------
	// First fill: when the table is empty (a new database, or the first
	// start after this feature arrived), load the starting text. After that
	// the database is the only copy; this never overwrites anything.
	// ------------------------------------------------------------------
	public async Task<int> SeedIfEmptyAsync(CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		if (await db.ToolListings.AnyAsync(ct))
			return 0;

		using var stream = typeof(ToolListingService).Assembly.GetManifestResourceStream("ToolListings.seed.json")
			?? throw new InvalidOperationException("ToolListings.seed.json isn't embedded.");
		var seed = await JsonSerializer.DeserializeAsync<List<ToolListingData>>(stream, Json, ct) ?? [];
		foreach (var data in seed)
			db.ToolListings.Add(data.ToEntity());
		await db.SaveChangesAsync(ct);
		return seed.Count;
	}

	// ------------------------------------------------------------------
	// Copy from live
	// ------------------------------------------------------------------

	// Every row as plain data, for /api/tools/export. Hidden rows only when
	// the caller proved the shared ToolSync:Token.
	public async Task<List<ToolListingData>> ExportAsync(bool includeHidden, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		return (await db.ToolListings.AsNoTracking()
				.Where(l => includeHidden || l.IsVisible)
				.OrderBy(l => l.SortOrder).ThenBy(l => l.Key)
				.ToListAsync(ct))
			.Select(ToolListingData.From)
			.ToList();
	}

	public static bool TokenMatches(string? configured, string? presented) =>
		!string.IsNullOrEmpty(configured) && !string.IsNullOrEmpty(presented)
		&& CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(configured), Encoding.UTF8.GetBytes(presented));

	public sealed record SyncPreview(List<ToolListingData> Added, List<ToolListingData> Changed, List<string> OnlyHere, List<ToolListingData> All);

	// What copying would do: rows new here, rows that differ, and rows that
	// exist only here (kept, never deleted).
	public async Task<SyncPreview> PreviewAsync(IReadOnlyList<ToolListingData> remote, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var local = (await db.ToolListings.AsNoTracking().ToListAsync(ct))
			.ToDictionary(l => l.Key, ToolListingData.From, StringComparer.OrdinalIgnoreCase);

		var added = remote.Where(r => !local.ContainsKey(r.Key)).ToList();
		var changed = remote.Where(r => local.TryGetValue(r.Key, out var mine) && mine != r).ToList();
		var onlyHere = local.Keys.Where(k => !remote.Any(r => string.Equals(r.Key, k, StringComparison.OrdinalIgnoreCase))).OrderBy(k => k).ToList();
		return new SyncPreview(added, changed, onlyHere, remote.ToList());
	}

	// Adds and updates rows to match; rows only here are left alone.
	public async Task<int> ApplyAsync(IReadOnlyList<ToolListingData> remote, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var count = 0;
		foreach (var data in remote)
		{
			if (data.Key.Length == 0 || !data.Key.All(char.IsAsciiLetterOrDigit))
				continue;
			var row = await db.ToolListings.FirstOrDefaultAsync(l => l.Key == data.Key, ct);
			if (row is null)
			{
				row = new ToolListing { Key = data.Key };
				db.ToolListings.Add(row);
			}
			else if (ToolListingData.From(row) == data)
				continue;
			Copy(data.ToEntity(), row);
			row.UpdatedAtUtc = DateTimeOffset.UtcNow;
			count++;
		}
		await db.SaveChangesAsync(ct);
		return count;
	}

	// Reads another site's /api/tools/export (live, normally).
	public static async Task<List<ToolListingData>> FetchAsync(HttpClient http, string sourceUrl, string? token, CancellationToken ct = default)
	{
		using var request = new HttpRequestMessage(HttpMethod.Get, sourceUrl.TrimEnd('/') + "/api/tools/export");
		if (!string.IsNullOrEmpty(token))
			request.Headers.Add(ExportTokenHeader, token);
		using var response = await http.SendAsync(request, ct);
		response.EnsureSuccessStatusCode();
		await using var stream = await response.Content.ReadAsStreamAsync(ct);
		return await JsonSerializer.DeserializeAsync<List<ToolListingData>>(stream, Json, ct) ?? [];
	}

	public const string ExportTokenHeader = "X-Tool-Sync-Token";

	public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

	public static IEnumerable<string> FeatureLines(string? text) => Split(text, '\n');

	private static IEnumerable<string> Split(string? text, char separator) =>
		(text ?? string.Empty).Split(separator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

	private static ToolListing Placeholder(RegisteredTool tool) => new()
	{
		Key = tool.Name,
		Name = tool.Manifest.DisplayName,
		Summary = "No description yet.",
		Status = ReleaseStatus.InDevelopment,
		Category = tool.Manifest.Category,
		IconClass = tool.Manifest.IconClass,
		IsVisible = false,
		SortOrder = int.MaxValue,
	};

	private static void Copy(ToolListing from, ToolListing to)
	{
		to.Name = from.Name.Trim();
		to.Summary = from.Summary.Trim();
		to.Status = ReleaseStatus.Normalize(from.Status);
		to.IsCore = from.IsCore;
		to.Category = from.Category?.Trim() ?? string.Empty;
		to.IconClass = Clean(from.IconClass);
		to.Tile = Clean(from.Tile);
		to.IsVisible = from.IsVisible;
		to.ShowOnHomePage = from.ShowOnHomePage;
		to.ForTypes = Clean(from.ForTypes);
		to.AboutMarkdown = Clean(from.AboutMarkdown);
		to.FeaturesReady = Clean(from.FeaturesReady);
		to.FeaturesBuilding = Clean(from.FeaturesBuilding);
		to.FeaturesPlanned = Clean(from.FeaturesPlanned);
		to.HelpMarkdown = Clean(from.HelpMarkdown);
		to.SortOrder = from.SortOrder;
	}

	private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Replace("\r\n", "\n").Trim();
}

// A ToolListing as plain data: the seed file and /api/tools/export. Record
// equality is what "changed" means when copying from live.
public sealed record ToolListingData
{
	public string Key { get; init; } = string.Empty;
	public string Name { get; init; } = string.Empty;
	public string Summary { get; init; } = string.Empty;
	public string Status { get; init; } = ReleaseStatus.Concept;
	public bool IsCore { get; init; }
	public string Category { get; init; } = string.Empty;
	public string? IconClass { get; init; }
	public string? Tile { get; init; }
	public bool IsVisible { get; init; }
	public bool ShowOnHomePage { get; init; }
	public string? ForTypes { get; init; }
	public string? AboutMarkdown { get; init; }
	public string? FeaturesReady { get; init; }
	public string? FeaturesBuilding { get; init; }
	public string? FeaturesPlanned { get; init; }
	public string? HelpMarkdown { get; init; }
	public int SortOrder { get; init; }

	public static ToolListingData From(ToolListing l) => new()
	{
		Key = l.Key, Name = l.Name, Summary = l.Summary, Status = l.Status, IsCore = l.IsCore,
		Category = l.Category, IconClass = Norm(l.IconClass), Tile = Norm(l.Tile), IsVisible = l.IsVisible,
		ShowOnHomePage = l.ShowOnHomePage, ForTypes = Norm(l.ForTypes), AboutMarkdown = Norm(l.AboutMarkdown),
		FeaturesReady = Norm(l.FeaturesReady), FeaturesBuilding = Norm(l.FeaturesBuilding),
		FeaturesPlanned = Norm(l.FeaturesPlanned), HelpMarkdown = Norm(l.HelpMarkdown), SortOrder = l.SortOrder,
	};

	public ToolListing ToEntity() => new()
	{
		Key = Key, Name = Name, Summary = Summary, Status = ReleaseStatus.Normalize(Status), IsCore = IsCore, Category = Category,
		IconClass = Norm(IconClass), Tile = Norm(Tile), IsVisible = IsVisible, ShowOnHomePage = ShowOnHomePage,
		ForTypes = Norm(ForTypes), AboutMarkdown = Norm(AboutMarkdown), FeaturesReady = Norm(FeaturesReady),
		FeaturesBuilding = Norm(FeaturesBuilding), FeaturesPlanned = Norm(FeaturesPlanned),
		HelpMarkdown = Norm(HelpMarkdown), SortOrder = SortOrder,
	};

	// Empty and missing mean the same, so they never count as a change.
	private static string? Norm(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Replace("\r\n", "\n").Trim();
}
