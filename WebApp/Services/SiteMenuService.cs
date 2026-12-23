using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Entities;
using SiteEngine.Enums;

namespace WebApp.Services;

// Editor input for a menu section the group adds or changes.
public record SiteSectionEdit
{
	public Guid? Id { get; init; }                // null = new section of pages
	public string Title { get; init; } = string.Empty;
	public string? Intro { get; init; }
	public bool ShowInMenu { get; init; } = true;

	// A search box above a section's pages (sections of pages only).
	public bool ShowSearch { get; init; }

	// A drop-down of its pages in the menu (sections of pages only).
	public bool ShowPagesInMenu { get; init; }

	// Its pages in A-Z order by title instead of by hand (sections of pages only).
	public bool SortPagesByTitle { get; init; }

	// "Roles that can edit" role Ids; null leaves them as they are.
	public IReadOnlyCollection<Guid>? EditorRoleIds { get; init; }
}

// Editor input for a page.
public record SitePageEdit
{
	public Guid? Id { get; init; }                // null = new page
	public Guid SectionId { get; init; }
	public string Title { get; init; } = string.Empty;
	public string? Summary { get; init; }
	public string Body { get; init; } = string.Empty;
	public ContentVisibility Visibility { get; init; } = ContentVisibility.Public;
	public DateOnly? LastReviewedOn { get; init; }

	// The type's suggestion a new page is made from (TypeHomeBox.Key), if any.
	public string? Key { get; init; }
}

public record SiteMenuResult(bool Success, string? Error, Guid? Id = null);

// One menu section as visitors see it: where it goes, and its pages for the sub-menu.
public record MenuSection(SiteSection Section, string Href, IReadOnlyList<SitePage> Pages);

// A group website's menu (SiteSection) and pages (SitePage): what visitors
// see, and what its admins change at Site admin → Menu & pages. Who may edit
// is the page's job (the Website's EditPages action); this service keeps every
// read and write inside the site it's given, and gives a site the default
// menu the first time it's asked.
public class SiteMenuService(IDbContextFactory<AppDbContext> dbFactory, SiteAddresses addresses)
{
	public const int MaxBodyLength = 50_000;

	// Where a section lives. Built-in sections have their own pages.
	public static string HrefOf(SiteSection section) => section.Kind switch
	{
		SectionKind.News => "/news",
		SectionKind.Calendar => "/calendar",
		SectionKind.Contact => "/contact",
		SectionKind.Members => "/members",
		SectionKind.Home => "/",
		_ => "/" + section.Slug,
	};

	public static string HrefOf(SiteSection section, SitePage page) =>
		section.Kind == SectionKind.Home ? "/" : $"{HrefOf(section)}/{page.Slug}";

	public static bool HoldsPages(SectionKind kind) => kind is SectionKind.Pages or SectionKind.Members or SectionKind.Home;

	// A section with an address of its own (/{slug}): not the home page's boxes.
	public static bool HasOwnPage(SectionKind kind) => kind is SectionKind.Pages or SectionKind.Members;

	// ------------------------------------------------------------------
	// Reading
	// ------------------------------------------------------------------

	// The menu after Home, in order: shown sections, each with the pages this
	// visitor may see. Members is left to the layout (members only).
	public async Task<List<MenuSection>> GetMenuAsync(Guid siteId, bool isMember, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		await EnsureAsync(db, siteId, ct);
		var sections = await db.SiteSections.AsNoTracking()
			.Where(s => s.SiteId == siteId && s.ShowInMenu)
			.Include(s => s.Pages)
			.OrderBy(s => s.SortOrder)
			.ToListAsync(ct);
		return sections.Select(s => new MenuSection(s, HrefOf(s), VisiblePages(s, isMember))).ToList();
	}

	public async Task<SiteSection?> FindSectionAsync(Guid siteId, string slug, CancellationToken ct = default)
	{
		slug = slug.Trim().ToLowerInvariant();
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		await EnsureAsync(db, siteId, ct);
		return await db.SiteSections.AsNoTracking().Include(s => s.Pages)
			.FirstOrDefaultAsync(s => s.SiteId == siteId && s.Slug == slug, ct);
	}

	public async Task<SiteSection?> FindSectionByKindAsync(Guid siteId, SectionKind kind, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		await EnsureAsync(db, siteId, ct);
		return await db.SiteSections.AsNoTracking().Include(s => s.Pages)
			.FirstOrDefaultAsync(s => s.SiteId == siteId && s.Kind == kind, ct);
	}

	// A section's pages this visitor may see, in order.
	public static IReadOnlyList<SitePage> VisiblePages(SiteSection section, bool isMember) =>
		InOrder(section, section.Pages
			.Where(p => isMember || (section.Kind != SectionKind.Members && p.Visibility == ContentVisibility.Public)))
			.ToList();

	// A section's pages in its order: A-Z by title when it's set to (SortPagesByTitle),
	// else the order set by hand.
	public static IEnumerable<SitePage> InOrder(SiteSection section, IEnumerable<SitePage> pages) =>
		section.SortPagesByTitle && HasOwnPage(section.Kind)
			? pages.OrderBy(p => p.Title, StringComparer.InvariantCultureIgnoreCase).ThenBy(p => p.SortOrder)
			: pages.OrderBy(p => p.SortOrder).ThenBy(p => p.Title);

	// Every section with every page, for the editor.
	public async Task<List<SiteSection>> ListForEditingAsync(Guid siteId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		await EnsureAsync(db, siteId, ct);
		var sections = await db.SiteSections.AsNoTracking()
			.Where(s => s.SiteId == siteId)
			.Include(s => s.Pages)
			.OrderBy(s => s.SortOrder)
			.ToListAsync(ct);
		foreach (var s in sections)
			s.Pages = InOrder(s, s.Pages).ToList();
		return sections;
	}

	// The home page's boxes this visitor may see, in order.
	public async Task<IReadOnlyList<SitePage>> GetHomeBoxesAsync(Guid siteId, bool isMember, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		await EnsureAsync(db, siteId, ct);
		var home = await db.SiteSections.AsNoTracking().Include(s => s.Pages)
			.FirstOrDefaultAsync(s => s.SiteId == siteId && s.Kind == SectionKind.Home, ct);
		return home is null ? [] : VisiblePages(home, isMember);
	}

	// The boxes the site's Organization Type suggests that the site hasn't
	// made yet, in the type's order. Nothing shows on the site until a group
	// makes one.
	public async Task<List<TypeHomeBox>> SuggestedBoxesAsync(Guid siteId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var typeId = await db.Organizations.Where(o => o.SiteId == siteId).Select(o => (int?)o.OrganizationTypeId).FirstOrDefaultAsync(ct);
		if (typeId is null)
			return [];
		var used = await db.SitePages.Where(p => p.SiteId == siteId && p.Key != null).Select(p => p.Key!).ToListAsync(ct);
		return (await db.TypeHomeBoxes.AsNoTracking().Where(b => b.OrganizationTypeId == typeId).ToListAsync(ct))
			.Where(b => !used.Contains(b.Key))
			.OrderBy(b => b.SortOrder).ThenBy(b => b.Title)
			.ToList();
	}

	public async Task<SitePage?> GetPageAsync(Guid siteId, Guid id, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		return await db.SitePages.AsNoTracking().Include(p => p.Section)
			.FirstOrDefaultAsync(p => p.Id == id && p.SiteId == siteId, ct);
	}

	// A site with no menu yet gets its type's starter menu (TypeSiteSection),
	// or the built-in one for its kind. One made before the home page's boxes
	// gets that section.
	public static async Task EnsureAsync(AppDbContext db, Guid siteId, CancellationToken ct = default)
	{
		var kinds = await db.SiteSections.Where(s => s.SiteId == siteId).Select(s => s.Kind).ToListAsync(ct);
		if (kinds.Contains(SectionKind.Home))
			return;
		var slugs = await db.SiteSections.Where(s => s.SiteId == siteId).Select(s => s.Slug).ToListAsync(ct);
		var type = await db.Organizations.Where(o => o.SiteId == siteId)
			.Select(o => new { o.OrganizationTypeId, o.OrganizationType.Kind, o.OrganizationType.MemberName, o.OrganizationType.MemberPluralName })
			.FirstOrDefaultAsync(ct);
		// The members-only section is called what this type calls its members
		// ("Customers"); a type that names none keeps its starter's title.
		var membersTitle = type is null || (string.IsNullOrWhiteSpace(type.MemberName) && string.IsNullOrWhiteSpace(type.MemberPluralName))
			? null
			: TerminologyService.MembersWord(type.MemberName, type.MemberPluralName);
		var starter = await StarterAsync(db, type?.OrganizationTypeId, type?.Kind ?? OrganizationKind.CommunityGroup, ct);
		var order = 10;
		foreach (var premade in starter.Where(p => kinds.Count == 0 || p.Kind == SectionKind.Home))
		{
			db.SiteSections.Add(new SiteSection
			{
				SiteId = siteId, Kind = premade.Kind, Key = premade.Key,
				Title = premade.Kind == SectionKind.Members ? membersTitle ?? premade.Title : premade.Title,
				Slug = Unique(premade.Slug, slugs.Contains), Intro = premade.Intro, SortOrder = order,
				ShowInMenu = premade.Kind != SectionKind.Home,
			});
			slugs.Add(premade.Slug);
			order += 10;
		}
		try
		{
			await db.SaveChangesAsync(ct);
		}
		catch (DbUpdateException)
		{
			// Two first visits at once: the other one made it.
			db.ChangeTracker.Clear();
		}
	}

	// The menu a new site of this type starts with: the type's own starter
	// sections in order, or the built-in one for its kind. Every site always
	// gets a Members section and the home page's boxes, even when a type's
	// starter leaves them out.
	public static async Task<IReadOnlyList<SiteSection.Premade>> StarterAsync(
		AppDbContext db, int? typeId, OrganizationKind kind, CancellationToken ct = default)
	{
		var own = typeId is null ? [] : await db.TypeSiteSections.AsNoTracking()
			.Where(s => s.OrganizationTypeId == typeId)
			.OrderBy(s => s.SortOrder).ThenBy(s => s.Title)
			.ToListAsync(ct);
		if (own.Count == 0)
			return SiteSection.StarterFor(kind);
		var menu = own.Select(s => new SiteSection.Premade(s.Key, s.Title, s.Slug, s.Kind, s.Intro)).ToList();
		var builtIn = SiteSection.StarterFor(kind);
		foreach (var required in new[] { SectionKind.Members, SectionKind.Home })
			if (!menu.Any(p => p.Kind == required))
				menu.Add(builtIn.First(p => p.Kind == required));
		return menu;
	}

	// ------------------------------------------------------------------
	// Sections
	// ------------------------------------------------------------------

	// A new section is a section of pages, added at the end of the menu, with
	// an address from its title. Renaming keeps the address, so links keep
	// working. Members always shows (to members).
	public async Task<SiteMenuResult> SaveSectionAsync(Guid siteId, SiteSectionEdit edit, CancellationToken ct = default)
	{
		if (string.IsNullOrWhiteSpace(edit.Title))
			return new SiteMenuResult(false, "Please enter a name for the section.");
		if (edit.Title.Trim().Length > 40)
			return new SiteMenuResult(false, "Keep the name short (40 characters or fewer): it goes in the menu.");
		if (edit.Intro?.Trim().Length > 1000)
			return new SiteMenuResult(false, "The introduction must be 1,000 characters or fewer.");

		await using var db = await dbFactory.CreateDbContextAsync(ct);
		await EnsureAsync(db, siteId, ct);

		SiteSection section;
		if (edit.Id is Guid id)
		{
			var existing = await db.SiteSections.FirstOrDefaultAsync(s => s.Id == id && s.SiteId == siteId, ct);
			if (existing is null)
				return new SiteMenuResult(false, "That section no longer exists.");
			section = existing;
		}
		else
		{
			var slug = SitePage.SlugFrom(edit.Title);
			var taken = await db.SiteSections.Where(s => s.SiteId == siteId).Select(s => s.Slug).ToListAsync(ct);
			slug = Unique(slug, s => taken.Contains(s) || addresses.IsTaken(s));
			section = new SiteSection
			{
				SiteId = siteId, Kind = SectionKind.Pages, Slug = slug,
				SortOrder = await NextOrderAsync(db.SiteSections.Where(s => s.SiteId == siteId).Select(s => s.SortOrder), ct),
			};
			db.SiteSections.Add(section);
		}

		section.Title = edit.Title.Trim();
		section.Intro = string.IsNullOrWhiteSpace(edit.Intro) ? null : edit.Intro.Trim();
		if (edit.EditorRoleIds is not null && HasOwnPage(section.Kind))
			section.EditorRoles = SiteSection.FormatIds(edit.EditorRoleIds);
		section.ShowSearch = HasOwnPage(section.Kind) && edit.ShowSearch;
		section.ShowPagesInMenu = HasOwnPage(section.Kind) && edit.ShowPagesInMenu;
		section.SortPagesByTitle = HasOwnPage(section.Kind) && edit.SortPagesByTitle;
		section.ShowInMenu = section.Kind switch
		{
			SectionKind.Members => true,
			SectionKind.Home => false,
			_ => edit.ShowInMenu,
		};
		section.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(ct);
		return new SiteMenuResult(true, null, section.Id);
	}

	public async Task MoveSectionAsync(Guid siteId, Guid id, bool up, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var sections = await db.SiteSections.Where(s => s.SiteId == siteId && s.Kind != SectionKind.Home).OrderBy(s => s.SortOrder).ToListAsync(ct);
		if (Swap(sections, sections.FindIndex(s => s.Id == id), up))
		{
			for (var i = 0; i < sections.Count; i++)
				sections[i].SortOrder = (i + 1) * 10;
			await db.SaveChangesAsync(ct);
		}
	}

	// Only a section of pages can go, with its pages; built-in ones are hidden instead.
	public async Task<SiteMenuResult> DeleteSectionAsync(Guid siteId, Guid id, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var section = await db.SiteSections.FirstOrDefaultAsync(s => s.Id == id && s.SiteId == siteId, ct);
		if (section is null)
			return new SiteMenuResult(false, "That section no longer exists.");
		if (section.Kind != SectionKind.Pages)
			return new SiteMenuResult(false, $"{section.Title} is built in. Hide it from the menu instead.");
		db.SiteSections.Remove(section);
		await db.SaveChangesAsync(ct);
		return new SiteMenuResult(true, null);
	}

	// ------------------------------------------------------------------
	// Pages
	// ------------------------------------------------------------------

	public static string? Validate(SitePageEdit edit)
	{
		if (string.IsNullOrWhiteSpace(edit.Title))
			return "Please enter a title.";
		if (edit.Title.Trim().Length > 200)
			return "The title must be 200 characters or fewer.";
		if (edit.Summary?.Trim().Length > 300)
			return "The one-line summary must be 300 characters or fewer.";
		if (edit.Body.Length > MaxBodyLength)
			return "The page is too long. Split it into two pages.";
		return null;
	}

	// A new page gets an address from its title, unique in its section, and
	// goes last in it. A page keeps its address unless it moves to another
	// section, so links to it keep working.
	public async Task<SiteMenuResult> SavePageAsync(Guid siteId, SitePageEdit edit, string? identityUserId, CancellationToken ct = default)
	{
		var error = Validate(edit);
		if (error is not null)
			return new SiteMenuResult(false, error);

		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var section = await db.SiteSections.FirstOrDefaultAsync(s => s.Id == edit.SectionId && s.SiteId == siteId, ct);
		if (section is null || !HoldsPages(section.Kind))
			return new SiteMenuResult(false, "Please choose a section that holds pages.");

		SitePage page;
		if (edit.Id is Guid id)
		{
			var existing = await db.SitePages.FirstOrDefaultAsync(p => p.Id == id && p.SiteId == siteId, ct);
			if (existing is null)
				return new SiteMenuResult(false, "That page no longer exists.");
			page = existing;
		}
		else
		{
			page = new SitePage { SiteId = siteId, Key = string.IsNullOrWhiteSpace(edit.Key) ? null : edit.Key.Trim() };
			db.SitePages.Add(page);
		}

		if (edit.Id is null || page.SectionId != section.Id)
		{
			var taken = await db.SitePages.Where(p => p.SectionId == section.Id && p.Id != page.Id).Select(p => p.Slug).ToListAsync(ct);
			page.Slug = Unique(SitePage.SlugFrom(edit.Title), taken.Contains);
			page.SortOrder = await NextOrderAsync(db.SitePages.Where(p => p.SectionId == section.Id && p.Id != page.Id).Select(p => p.SortOrder), ct);
			page.SectionId = section.Id;
		}

		page.Title = edit.Title.Trim();
		page.Summary = section.Kind == SectionKind.Home || string.IsNullOrWhiteSpace(edit.Summary) ? null : edit.Summary.Trim();
		page.Body = edit.Body.Trim();
		page.Visibility = section.Kind == SectionKind.Members ? ContentVisibility.Members : edit.Visibility;
		page.LastReviewedOn = edit.LastReviewedOn;
		page.UpdatedAtUtc = DateTimeOffset.UtcNow;
		page.UpdatedByIdentityUserId = identityUserId;

		await db.SaveChangesAsync(ct);
		return new SiteMenuResult(true, null, page.Id);
	}

	public async Task MovePageAsync(Guid siteId, Guid id, bool up, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var page = await db.SitePages.FirstOrDefaultAsync(p => p.Id == id && p.SiteId == siteId, ct);
		if (page is null)
			return;
		var pages = await db.SitePages.Where(p => p.SectionId == page.SectionId)
			.OrderBy(p => p.SortOrder).ThenBy(p => p.Title).ToListAsync(ct);
		if (Swap(pages, pages.FindIndex(p => p.Id == id), up))
		{
			for (var i = 0; i < pages.Count; i++)
				pages[i].SortOrder = (i + 1) * 10;
			await db.SaveChangesAsync(ct);
		}
	}

	public async Task<bool> DeletePageAsync(Guid siteId, Guid id, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		return await db.SitePages.Where(p => p.Id == id && p.SiteId == siteId).ExecuteDeleteAsync(ct) > 0;
	}

	// Good to Know and Get Involved were posts before pages existed. Each
	// becomes a page in that premade section (its text, then its link as a
	// button), and the post goes. Runs at startup; does nothing once moved.
	public async Task<int> MoveLegacyPostsAsync(CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var posts = await db.SiteContentItems
			.Where(i => i.Kind == ContentKind.GoodToKnow || i.Kind == ContentKind.GetInvolved)
			.OrderBy(i => i.SortOrder).ThenBy(i => i.Title)
			.ToListAsync(ct);
		foreach (var post in posts)
		{
			await EnsureAsync(db, post.SiteId, ct);
			var key = post.Kind == ContentKind.GoodToKnow ? "GoodToKnow" : "GetInvolved";
			var section = await db.SiteSections.FirstOrDefaultAsync(s => s.SiteId == post.SiteId && s.Key == key, ct)
				?? await db.SiteSections.FirstAsync(s => s.SiteId == post.SiteId && s.Kind == SectionKind.Pages, ct);
			var body = post.Summary ?? string.Empty;
			if (!string.IsNullOrWhiteSpace(post.LinkUrl))
				body += $"\n\n[{(string.IsNullOrWhiteSpace(post.LinkLabel) ? "More details" : post.LinkLabel)}]({post.LinkUrl})";
			var taken = await db.SitePages.Where(p => p.SectionId == section.Id).Select(p => p.Slug).ToListAsync(ct);
			taken.AddRange(db.SitePages.Local.Where(p => p.SectionId == section.Id).Select(p => p.Slug));
			db.SitePages.Add(new SitePage
			{
				SiteId = post.SiteId, SectionId = section.Id, Title = post.Title,
				Slug = Unique(SitePage.SlugFrom(post.Title), taken.Contains),
				Body = body.Trim(), Visibility = post.Visibility, LastReviewedOn = post.LastReviewedOn,
				SortOrder = (taken.Count + 1) * 10, UpdatedByIdentityUserId = post.UpdatedByIdentityUserId,
			});
			db.SiteContentItems.Remove(post);
		}
		await db.SaveChangesAsync(ct);
		return posts.Count;
	}

	// ------------------------------------------------------------------

	private static bool Swap<T>(List<T> list, int index, bool up)
	{
		var other = up ? index - 1 : index + 1;
		if (index < 0 || other < 0 || other >= list.Count)
			return false;
		(list[index], list[other]) = (list[other], list[index]);
		return true;
	}

	private static async Task<int> NextOrderAsync(IQueryable<int> orders, CancellationToken ct) =>
		(await orders.Select(o => (int?)o).MaxAsync(ct) ?? 0) + 10;

	private static string Unique(string slug, Func<string, bool> taken)
	{
		if (!taken(slug))
			return slug;
		for (var n = 2; ; n++)
			if (!taken($"{slug}-{n}"))
				return $"{slug}-{n}";
	}
}
