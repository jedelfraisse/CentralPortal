using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Entities;
using SiteEngine.Enums;

namespace WebApp.Services;

public record TypeSiteSectionEdit
{
	public Guid? Id { get; init; }
	public SectionKind Kind { get; init; } = SectionKind.Pages;
	public string Title { get; init; } = string.Empty;
	public string? Slug { get; init; }
	public string? Intro { get; init; }
	public int SortOrder { get; init; }
}

// An Organization Type's website starter (md/GroupsAndBusinesses.md section 3),
// edited on Global Admin → Organization Types → Website: the look a new site
// starts with, where its logo comes from, and the menu it starts with. A new
// site copies them once (SiteAdminService.CreateSiteForOrganizationAsync,
// SiteMenuService.EnsureAsync); existing sites never change.
public partial class TypeWebsiteService(IDbContextFactory<AppDbContext> dbFactory)
{
	// The kinds a starter section can be. Home (the home page's boxes) is
	// always added, so it isn't offered.
	public static readonly IReadOnlyList<SectionKind> SectionKinds =
		[SectionKind.Pages, SectionKind.News, SectionKind.Calendar, SectionKind.Contact, SectionKind.Members];

	public static string KindLabel(SectionKind kind) => kind switch
	{
		SectionKind.Pages => "Pages the group writes",
		SectionKind.News => "News",
		SectionKind.Calendar => "Calendar",
		SectionKind.Contact => "Contact",
		SectionKind.Members => "Members only",
		_ => kind.ToString(),
	};

	public async Task<List<TypeSiteSection>> ListSectionsAsync(int organizationTypeId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		return await db.TypeSiteSections.AsNoTracking()
			.Where(s => s.OrganizationTypeId == organizationTypeId)
			.OrderBy(s => s.SortOrder).ThenBy(s => s.Title)
			.ToListAsync(ct);
	}

	public sealed record Settings(OrganizationKind Kind, string? DefaultLayout, TypeLogoRule LogoRule, string? DefaultThemeKey = null);

	public async Task<Settings?> GetSettingsAsync(int organizationTypeId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		return await db.OrganizationTypes.Where(t => t.Id == organizationTypeId)
			.Select(t => new Settings(t.Kind, t.DefaultLayout, t.LogoRule, t.DefaultThemeKey))
			.FirstOrDefaultAsync(ct);
	}

	// The default look (a SiteLayouts key, or null for "by kind") and logo rule.
	public async Task<string?> SaveSettingsAsync(int organizationTypeId, string? defaultLayout, TypeLogoRule logoRule,
		string? defaultThemeKey = null, CancellationToken ct = default)
	{
		if (!string.IsNullOrEmpty(defaultLayout) && !SiteLayouts.IsKnown(defaultLayout))
			return "That look isn't one Central Portal offers.";
		if (!Enum.IsDefined(logoRule))
			return "Pick where the logo comes from.";
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var type = await db.OrganizationTypes.FirstOrDefaultAsync(t => t.Id == organizationTypeId, ct);
		if (type is null)
			return "Organization type not found.";
		type.DefaultLayout = string.IsNullOrEmpty(defaultLayout) ? null : defaultLayout;
		type.LogoRule = logoRule;
		// A default theme must be for the look new sites start with.
		defaultThemeKey = string.IsNullOrWhiteSpace(defaultThemeKey) ? null : defaultThemeKey;
		if (defaultThemeKey is not null && !await db.Themes.AnyAsync(t => t.Key == defaultThemeKey && t.Layout == type.StarterLayout, ct))
			return $"That theme isn't a {type.StarterLayout} theme.";
		type.DefaultThemeKey = defaultThemeKey;
		await db.SaveChangesAsync(ct);
		return null;
	}

	// Copies the built-in starter for the type's kind into its own list, so
	// it can be changed.
	public async Task<string?> CustomizeAsync(int organizationTypeId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var type = await db.OrganizationTypes.FirstOrDefaultAsync(t => t.Id == organizationTypeId, ct);
		if (type is null)
			return "Organization type not found.";
		if (await db.TypeSiteSections.AnyAsync(s => s.OrganizationTypeId == organizationTypeId, ct))
			return "This type already has its own starter menu.";
		var order = 10;
		foreach (var premade in SiteSection.StarterFor(type.Kind).Where(p => p.Kind != SectionKind.Home))
		{
			db.TypeSiteSections.Add(new TypeSiteSection
			{
				OrganizationTypeId = organizationTypeId, Key = premade.Key, Kind = premade.Kind,
				Title = premade.Title, Slug = premade.Slug, Intro = premade.Intro, SortOrder = order,
			});
			order += 10;
		}
		await db.SaveChangesAsync(ct);
		return null;
	}

	[GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
	private static partial Regex SlugPattern();

	public async Task<string?> SaveSectionAsync(int organizationTypeId, TypeSiteSectionEdit edit, CancellationToken ct = default)
	{
		if (string.IsNullOrWhiteSpace(edit.Title))
			return "Please enter a name for the section.";
		if (edit.Title.Trim().Length > 40)
			return "Keep the name short (40 characters or fewer): it goes in the menu.";
		if (OrganizationType.KeyFrom(edit.Title).Length == 0)
			return "The name needs at least one letter or digit.";
		if (!SectionKinds.Contains(edit.Kind))
			return "Pick what kind of section it is.";
		if (edit.Intro?.Trim().Length > 1000)
			return "The introduction must be 1,000 characters or fewer.";
		var slug = string.IsNullOrWhiteSpace(edit.Slug) ? SitePage.SlugFrom(edit.Title) : edit.Slug.Trim().ToLowerInvariant();
		if (slug.Length > 100 || !SlugPattern().IsMatch(slug))
			return "The address can use lower-case letters, numbers and hyphens, like good-to-know.";

		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var others = await db.TypeSiteSections.Where(s => s.OrganizationTypeId == organizationTypeId && s.Id != edit.Id).ToListAsync(ct);
		if (others.Any(s => s.Slug == slug))
			return "Another section in this starter menu already uses that address.";
		if (edit.Kind == SectionKind.Members && others.Any(s => s.Kind == SectionKind.Members))
			return "A site has one members-only section.";

		TypeSiteSection section;
		if (edit.Id is Guid id)
		{
			var existing = await db.TypeSiteSections.FirstOrDefaultAsync(s => s.Id == id && s.OrganizationTypeId == organizationTypeId, ct);
			if (existing is null)
				return "That section no longer exists.";
			section = existing;
		}
		else
		{
			var key = OrganizationType.KeyFrom(edit.Title);
			if (key.Length > 100)
				key = key[..100];
			if (others.Any(s => s.Key == key))
				return "This starter menu already has a section with that name.";
			section = new TypeSiteSection { OrganizationTypeId = organizationTypeId, Key = key };
			db.TypeSiteSections.Add(section);
		}

		section.Kind = edit.Kind;
		section.Title = edit.Title.Trim();
		section.Slug = slug;
		section.Intro = string.IsNullOrWhiteSpace(edit.Intro) ? null : edit.Intro.Trim();
		section.SortOrder = edit.SortOrder;
		section.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(ct);
		return null;
	}

	// Sites already made keep their menus: they're the groups' own.
	public async Task DeleteSectionAsync(int organizationTypeId, Guid id, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		await db.TypeSiteSections.Where(s => s.Id == id && s.OrganizationTypeId == organizationTypeId).ExecuteDeleteAsync(ct);
	}
}
