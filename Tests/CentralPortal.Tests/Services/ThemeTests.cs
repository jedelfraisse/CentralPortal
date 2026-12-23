using System.IO.Compression;
using System.Text;
using CentralPortal.Tests.Support;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.FileProviders;
using SiteEngine.Entities;
using SiteEngine.Enums;
using WebApp.Components.Layout;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

// Themes (md/GroupsAndBusinesses.md section 3): imported from a zip into the
// database, checked, versioned, exported, served, copied from live, and
// picked by a site with its layout options.
public class ThemeTests : IDisposable
{
	private readonly TestDb _db = new();
	private readonly string _root = Directory.CreateTempSubdirectory("cp-theme-").FullName;
	private readonly ThemeService _themes;
	private readonly SiteAdminService _sites;

	public ThemeTests()
	{
		_themes = new ThemeService(_db.Factory, new MemoryCache(new MemoryCacheOptions()));
		_sites = new SiteAdminService(_db.Factory, new PtaLogoGenerationService(new Env(_root)), userManager: null!);
	}

	public void Dispose()
	{
		_db.Dispose();
		Directory.Delete(_root, recursive: true);
	}

	private sealed class Env(string root) : IWebHostEnvironment
	{
		public string ContentRootPath { get; set; } = root;
		public string WebRootPath { get; set; } = root;
		public string EnvironmentName { get; set; } = "Test";
		public string ApplicationName { get; set; } = "Test";
		public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
		public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
	}

	private const string GarageJson = """
		{
		  "key": "garage-classic",
		  "name": "Garage classic",
		  "description": "Navy and amber, a photo of the bays behind the name.",
		  "layout": "Storefront",
		  "suits": ["AutoRepairShop"],
		  "colors": { "main": "#1f3a5f", "accent": "#e8a33d" },
		  "heroImage": "images/bays.jpg",
		  "options": { "hero": "photo-behind", "menuStyle": "pills" }
		}
		""";

	private const string GarageCss = """
		/* Self-hosted font */
		@font-face { font-family: Oswald; src: url("fonts/Oswald.woff2") format("woff2"); }
		.theme-garage-classic h1 { font-family: Oswald, sans-serif; }
		.theme-garage-classic .cp-band { background-image: url(images/bays.jpg); }
		""";

	private static Dictionary<string, byte[]> Garage(string? css = GarageCss, string json = GarageJson) => new()
	{
		["theme.json"] = Encoding.UTF8.GetBytes(json),
		["theme.css"] = Encoding.UTF8.GetBytes(css ?? ""),
		["fonts/Oswald.woff2"] = [1, 2, 3],
		["images/bays.jpg"] = [4, 5, 6],
	};

	private static MemoryStream Zip(IReadOnlyDictionary<string, byte[]> files, string folder = "")
	{
		var buffer = new MemoryStream();
		using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
			foreach (var (path, bytes) in files)
			{
				using var stream = zip.CreateEntry(folder + path).Open();
				stream.Write(bytes);
			}
		buffer.Position = 0;
		return buffer;
	}

	private async Task<Theme> ImportOfferedAsync()
	{
		var result = await _themes.ImportZipAsync(Zip(Garage()));
		Assert.True(result.Success, string.Join(" ", result.Problems));
		Assert.Null(await _themes.UpdateListingAsync(result.Theme!.Id, ReleaseStatus.Available, isVisible: true));
		return result.Theme;
	}

	private Site ShopSite()
	{
		var type = _db.AddOrganizationType("Auto repair shop", "Shop");
		var site = _db.AddSite("National Car Care");
		var org = _db.AddOrganization("National Car Care", type);
		using var db = _db.CreateContext();
		db.Organizations.Find(org.Id)!.SiteId = site.Id;
		db.SaveChanges();
		return site;
	}

	[Fact]
	public async Task A_theme_imports_as_a_hidden_concept_and_each_change_is_a_version()
	{
		// Zipped as its folder, the way people zip one.
		var first = await _themes.ImportZipAsync(Zip(Garage(), "garage-classic/"));
		Assert.True(first.Success, string.Join(" ", first.Problems));
		Assert.Equal((ReleaseStatus.Concept, false, "AutoRepairShop"), (first.Theme!.Status, first.Theme.IsVisible, first.Theme.Suits));

		// The same files again change nothing.
		var again = await _themes.ImportZipAsync(Zip(Garage()));
		Assert.Contains("Nothing changed", again.Message);

		var second = await _themes.ImportZipAsync(Zip(Garage(GarageCss + "\n.theme-garage-classic h2 { color: #333; }")));
		Assert.True(second.Success);
		var row = Assert.Single(await _themes.ListAsync());
		Assert.Equal(2, row.CurrentNumber);
		Assert.Equal([2, 1], row.Versions.Select(v => v.Number));

		// The site serves the current version's files...
		var css = await _themes.GetFileAsync("garage-classic", "theme.css");
		Assert.Contains("h2", Encoding.UTF8.GetString(css!.Value.Bytes));
		Assert.Equal(("text/css", 2), (css.Value.ContentType, css.Value.Version));
		Assert.Null(await _themes.GetFileAsync("garage-classic", "nope.css"));

		// ...and going back to version 1 is one step.
		Assert.Null(await _themes.UseVersionAsync(row.Theme.Id, row.Versions.Single(v => v.Number == 1).Id));
		css = await _themes.GetFileAsync("garage-classic", "theme.css");
		Assert.DoesNotContain("h2", Encoding.UTF8.GetString(css!.Value.Bytes));
	}

	[Fact]
	public async Task Export_gives_back_the_same_files()
	{
		var theme = await ImportOfferedAsync();
		var zip = await _themes.ExportAsync(theme.Id);
		Assert.Equal("garage-classic-v1.zip", zip!.Value.FileName);
		var (files, problems) = ThemeService.ReadZip(new MemoryStream(zip.Value.Zip));
		Assert.Empty(problems);
		Assert.Equal(ThemeService.HashOf(Garage()), ThemeService.HashOf(files));
	}

	[Theory]
	[InlineData("@import url(other.css);", "@import")]
	[InlineData("body { background: url(https://example.com/x.png); }", "outside the theme")]
	[InlineData("body { background: url(//cdn.example.com/x.png); }", "outside the theme")]
	[InlineData("body { background: url(/images/x.png); }", "outside the theme")]
	[InlineData("body { background: url(../secret.png); }", "outside the theme")]
	[InlineData("body { background: url(images/missing.png); }", "isn't in the zip")]
	[InlineData("@font-face { src: local(x), \"https://fonts.example.com/a.woff2\"; }", "outside the theme")]
	[InlineData("div { width: expression(alert(1)); }", "expression(")]
	public async Task A_stylesheet_may_only_use_the_themes_own_files(string css, string problem)
	{
		var result = await _themes.ImportFilesAsync(Garage(css));
		Assert.False(result.Success);
		Assert.Contains(result.Problems, p => p.Contains(problem));
	}

	[Fact]
	public async Task Comments_and_data_urls_are_fine()
	{
		var css = "/* url(https://example.com/x.png) */ .a { background: url(data:image/png;base64,AAAA); }";
		Assert.True((await _themes.ImportFilesAsync(Garage(css))).Success);
	}

	[Theory]
	[InlineData("index.html")]
	[InlineData("images/logo.svg")]
	[InlineData("script.js")]
	[InlineData("images/deep/x.png")]
	public async Task Only_theme_files_are_allowed(string path)
	{
		var files = Garage();
		files[path] = [1];
		var result = await _themes.ImportFilesAsync(files);
		Assert.False(result.Success);
		Assert.Contains(result.Problems, p => p.StartsWith(path));
	}

	[Theory]
	[InlineData("\"layout\": \"Storefront\"", "\"layout\": \"Magazine\"", "layout")]
	[InlineData("\"menuStyle\": \"pills\"", "\"menuStyle\": \"zigzag\"", "zigzag")]
	[InlineData("\"menuStyle\": \"pills\"", "\"sideColumn\": \"left\"", "no option")]
	[InlineData("\"key\": \"garage-classic\"", "\"key\": \"Garage Classic\"", "key")]
	[InlineData("\"main\": \"#1f3a5f\"", "\"main\": \"navy\"", "color")]
	[InlineData("images/bays.jpg\",", "images/missing.jpg\",", "heroImage")]
	public async Task Theme_json_is_checked(string from, string to, string problem)
	{
		var result = await _themes.ImportFilesAsync(Garage(json: GarageJson.Replace(from, to)));
		Assert.False(result.Success);
		Assert.Contains(result.Problems, p => p.Contains(problem));
	}

	[Fact]
	public async Task A_themes_layout_never_changes()
	{
		await ImportOfferedAsync();
		var community = GarageJson.Replace("\"Storefront\"", "\"Community\"").Replace("\"hero\": \"photo-behind\", ", "");
		var result = await _themes.ImportFilesAsync(Garage(json: community));
		Assert.False(result.Success);
		Assert.Contains("new key", result.Problems.Single());
	}

	[Fact]
	public async Task A_site_picks_an_offered_theme_and_its_own_options()
	{
		var site = ShopSite();
		var imported = await _themes.ImportZipAsync(Zip(Garage()));

		// Hidden: not offered, so not allowed.
		Assert.Empty(await _themes.OfferedForSiteAsync(site.Id, SiteLayouts.Storefront));
		Assert.False((await _sites.UpdateLookAsync(site.Id, SiteLayouts.Storefront, "garage-classic", null)).Success);

		await _themes.UpdateListingAsync(imported.Theme!.Id, ReleaseStatus.Available, true);
		Assert.Single(await _themes.OfferedForSiteAsync(site.Id, SiteLayouts.Storefront));
		Assert.Empty(await _themes.OfferedForSiteAsync(site.Id, SiteLayouts.Community));
		Assert.False((await _sites.UpdateLookAsync(site.Id, SiteLayouts.Community, "garage-classic", null)).Success);
		Assert.False((await _sites.UpdateLookAsync(site.Id, SiteLayouts.Storefront, "garage-classic",
			new Dictionary<string, string> { [LayoutOptions.Hero] = "fireworks" })).Success);

		var saved = await _sites.UpdateLookAsync(site.Id, SiteLayouts.Storefront, "garage-classic",
			new Dictionary<string, string> { [LayoutOptions.MenuStyle] = "underline" });
		Assert.True(saved.Success, saved.Error);

		// The group's choice, then the theme's, then the layout's default.
		var active = await _themes.GetActiveAsync(saved.Site!.ThemeKey, saved.Site.Layout);
		var look = SiteLook.For(saved.Site, active);
		Assert.Equal("underline", look.Option(LayoutOptions.MenuStyle));
		Assert.Equal("photo-behind", look.Option(LayoutOptions.Hero));
		Assert.Equal("both", look.Option(LayoutOptions.MainButton));
		Assert.Contains("theme-garage-classic", look.CssClasses);
		Assert.Equal("/themes/garage-classic/images/bays.jpg?v=1", active!.HeroImageHref);

		// Switching layout leaves the plain look; it can't be deleted while used...
		Assert.True((await _sites.UpdateLayoutAsync(site.Id, SiteLayouts.Community)).Success);
		using (var db = _db.CreateContext())
			Assert.Null(db.Sites.Find(site.Id)!.ThemeKey);

		// ...and a retired theme stops showing on sites that keep it.
		Assert.True((await _sites.UpdateLookAsync(site.Id, SiteLayouts.Storefront, "garage-classic", null)).Success);
		Assert.NotNull(await _themes.DeleteAsync(imported.Theme.Id));
		await _themes.UpdateListingAsync(imported.Theme.Id, ReleaseStatus.Retired, false);
		Assert.Null(await _themes.GetActiveAsync("garage-classic", SiteLayouts.Storefront));
	}

	[Fact]
	public void The_groups_own_colors_win_over_the_themes()
	{
		var theme = new ThemeManifest { Colors = new("#112233", "#aabbcc") };
		var plain = new Site { SiteName = "Shop" };
		var style = SiteLayoutBase.ThemeStyle(plain, theme);
		Assert.Contains("--primary-color:#112233;", style);
		Assert.Contains("--accent-color:#aabbcc;", style);
		Assert.Contains("--footer-color-1:#112233;", style);
		Assert.Contains("--footer-color-2:color-mix(in srgb, #112233 85%, #000);", style);

		var own = new Site { SiteName = "Shop", PrimaryColor = "#445566" };
		style = SiteLayoutBase.ThemeStyle(own, theme);
		Assert.Contains("--primary-color:#445566;", style);
		Assert.DoesNotContain("#112233", style);
	}

	[Fact]
	public async Task A_new_site_starts_with_its_types_default_theme()
	{
		await ImportOfferedAsync();
		var type = _db.AddOrganizationType("Auto repair shop", "Shop");
		using (var db = _db.CreateContext())
		{
			db.OrganizationTypes.Find(type.TypeId)!.Kind = OrganizationKind.Business;
			db.SaveChanges();
		}
		var website = new TypeWebsiteService(_db.Factory);
		Assert.NotNull(await website.SaveSettingsAsync(type.TypeId, SiteLayouts.Community, TypeLogoRule.None, "garage-classic"));
		Assert.Null(await website.SaveSettingsAsync(type.TypeId, null, TypeLogoRule.None, "garage-classic"));

		var org = _db.AddOrganization("National Car Care", type);
		var created = await _sites.CreateSiteForOrganizationAsync(org.Id, "carcare");
		Assert.True(created.Success, created.Error);
		using var check = _db.CreateContext();
		var site = check.Sites.Single(s => s.Hostname == "carcare");
		Assert.Equal((SiteLayouts.Storefront, "garage-classic"), (site.Layout, site.ThemeKey));
	}

	[Fact]
	public async Task Themes_copy_from_live_and_then_match()
	{
		await ImportOfferedAsync();
		var live = await _themes.ExportPackagesAsync(includeHidden: false);
		Assert.Single(live);

		using var stage = new TestDb();
		var stageThemes = new ThemeService(stage.Factory, new MemoryCache(new MemoryCacheOptions()));
		var preview = Assert.Single(await stageThemes.PreviewAsync(live));
		Assert.True(preview.IsNew);
		Assert.Empty(await stageThemes.ApplyAsync(live));

		Assert.Empty(await stageThemes.PreviewAsync(live));
		var copied = Assert.Single(await stageThemes.ListAsync());
		Assert.True(copied.Theme.IsOffered);
		Assert.Equal(1, copied.CurrentNumber);
	}

	// The theme folders in the repo (Themes/) are what gets imported on live:
	// each must pass the import check.
	[Fact]
	public async Task The_repos_theme_folders_import()
	{
		var dir = new DirectoryInfo(AppContext.BaseDirectory);
		while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "centralportal.slnx")))
			dir = dir.Parent;
		Assert.NotNull(dir);
		var folders = Directory.GetDirectories(Path.Combine(dir.FullName, "Themes"));
		Assert.NotEmpty(folders);
		foreach (var folder in folders)
		{
			var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
				.ToDictionary(f => Path.GetRelativePath(folder, f).Replace('\\', '/'), File.ReadAllBytes);
			var result = await _themes.ImportFilesAsync(files);
			Assert.True(result.Success, $"{Path.GetFileName(folder)}: {string.Join(" ", result.Problems)}");
		}
	}
}
