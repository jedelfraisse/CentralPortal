using CentralPortal.Tests.Support;
using SiteEngine.Entities;
using SiteEngine.Enums;
using SiteEngine.Tools;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

public class SiteMenuServiceTests : IDisposable
{
	private readonly TestDb _db = new();
	private readonly SiteMenuService _menu;
	private readonly Guid _siteId;

	public SiteMenuServiceTests()
	{
		_menu = new SiteMenuService(_db.Factory, new SiteAddresses(new ToolRegistry([])));
		_siteId = _db.AddSite().Id;
	}

	public void Dispose() => _db.Dispose();

	private async Task<SiteSection> SectionAsync(string key) =>
		(await _menu.ListForEditingAsync(_siteId)).Single(s => s.Key == key);

	private async Task<Guid> AddPageAsync(Guid sectionId, string title, ContentVisibility visibility = ContentVisibility.Public)
	{
		var result = await _menu.SavePageAsync(_siteId, new SitePageEdit { SectionId = sectionId, Title = title, Body = "Text", Visibility = visibility }, null);
		Assert.True(result.Success, result.Error);
		return result.Id!.Value;
	}

	[Fact]
	public async Task A_new_site_gets_the_default_menu_once()
	{
		var first = await _menu.ListForEditingAsync(_siteId);
		var again = await _menu.ListForEditingAsync(_siteId);

		Assert.Equal(["News", "Calendar", "Get Involved", "Good to Know", "About Us", "Contact", "Members", "Home page"], first.Select(s => s.Title));
		Assert.Equal(first.Count, again.Count);
	}

	[Fact]
	public async Task A_section_lists_its_pages_in_a_menu_drop_down_only_when_turned_on()
	{
		var section = await SectionAsync("GoodToKnow");
		await AddPageAsync(section.Id, "Hours");
		await AddPageAsync(section.Id, "Dress Code");

		WebApp.Components.Layout.OrganizationLayout.MenuItem Item() =>
			WebApp.Components.Layout.OrganizationLayout.MenuItemsFor(null, _menu.GetMenuAsync(_siteId, isMember: false).Result)
				.Single(i => i.Text == section.Title);

		Assert.Empty(Item().Children);

		var result = await _menu.SaveSectionAsync(_siteId, new SiteSectionEdit { Id = section.Id, Title = section.Title, ShowPagesInMenu = true });
		Assert.True(result.Success, result.Error);

		Assert.Equal(["Hours", "Dress Code"], Item().Children.Select(c => c.Text));
	}

	[Fact]
	public async Task A_section_can_sort_its_pages_A_to_Z_by_title()
	{
		var section = await SectionAsync("GoodToKnow");
		await AddPageAsync(section.Id, "Hours");
		await AddPageAsync(section.Id, "dress code");
		await AddPageAsync(section.Id, "Bus Routes");

		List<string> Titles() => SectionAsync("GoodToKnow").Result.Pages.Select(p => p.Title).ToList();
		Assert.Equal(["Hours", "dress code", "Bus Routes"], Titles());

		var result = await _menu.SaveSectionAsync(_siteId, new SiteSectionEdit { Id = section.Id, Title = section.Title, SortPagesByTitle = true });
		Assert.True(result.Success, result.Error);

		Assert.Equal(["Bus Routes", "dress code", "Hours"], Titles());
		var menuSection = (await _menu.GetMenuAsync(_siteId, isMember: false)).Single(s => s.Section.Id == section.Id);
		Assert.Equal(["Bus Routes", "dress code", "Hours"], menuSection.Pages.Select(p => p.Title));
	}

	[Fact]
	public async Task Built_in_sections_have_their_own_addresses_and_page_sections_use_their_slug()
	{
		var menu = await _menu.GetMenuAsync(_siteId, isMember: false);

		Assert.Equal(["/news", "/calendar", "/get-involved", "/good-to-know", "/about", "/contact", "/members"], menu.Select(m => m.Href));
	}

	[Fact]
	public async Task An_added_section_goes_last_with_an_address_from_its_name()
	{
		var result = await _menu.SaveSectionAsync(_siteId, new SiteSectionEdit { Title = "Sports & Clubs" });

		var sections = await _menu.ListForEditingAsync(_siteId);
		Assert.True(result.Success, result.Error);
		Assert.Equal(("Sports & Clubs", "sports-clubs", SectionKind.Pages), (sections[^1].Title, sections[^1].Slug, sections[^1].Kind));
	}

	[Fact]
	public async Task A_section_cant_take_an_address_in_use()
	{
		await _menu.SaveSectionAsync(_siteId, new SiteSectionEdit { Title = "News" });
		await _menu.SaveSectionAsync(_siteId, new SiteSectionEdit { Title = "Admin" });
		await _menu.SaveSectionAsync(_siteId, new SiteSectionEdit { Title = "Uploads" });

		var slugs = (await _menu.ListForEditingAsync(_siteId)).Select(s => s.Slug).ToList();
		Assert.Contains("news-2", slugs);
		Assert.Contains("admin-2", slugs);
		Assert.Contains("uploads-2", slugs);
		Assert.DoesNotContain("admin", slugs);
	}

	[Fact]
	public async Task Renaming_keeps_the_address()
	{
		var about = await SectionAsync("About");

		await _menu.SaveSectionAsync(_siteId, new SiteSectionEdit { Id = about.Id, Title = "Who We Are" });

		var renamed = await SectionAsync("About");
		Assert.Equal(("Who We Are", "about"), (renamed.Title, renamed.Slug));
	}

	[Fact]
	public async Task Section_names_are_short()
	{
		var result = await _menu.SaveSectionAsync(_siteId, new SiteSectionEdit { Title = new string('x', 41) });

		Assert.False(result.Success);
	}

	[Fact]
	public async Task Hidden_sections_leave_the_menu_but_members_always_shows()
	{
		var contact = await SectionAsync("Contact");
		var members = await SectionAsync("Members");

		await _menu.SaveSectionAsync(_siteId, new SiteSectionEdit { Id = contact.Id, Title = contact.Title, ShowInMenu = false });
		await _menu.SaveSectionAsync(_siteId, new SiteSectionEdit { Id = members.Id, Title = members.Title, ShowInMenu = false });

		var menu = await _menu.GetMenuAsync(_siteId, isMember: true);
		Assert.DoesNotContain(menu, m => m.Section.Key == "Contact");
		Assert.Contains(menu, m => m.Section.Key == "Members");
	}

	[Fact]
	public async Task Only_sections_of_pages_can_be_deleted_and_their_pages_go_with_them()
	{
		var news = await SectionAsync("News");
		var help = await SectionAsync("GetInvolved");
		await AddPageAsync(help.Id, "Volunteer");

		var builtIn = await _menu.DeleteSectionAsync(_siteId, news.Id);
		var pages = await _menu.DeleteSectionAsync(_siteId, help.Id);

		Assert.False(builtIn.Success);
		Assert.True(pages.Success, pages.Error);
		using var db = _db.CreateContext();
		Assert.Empty(db.SitePages);
	}

	[Fact]
	public async Task Sections_move_up_and_down()
	{
		var calendar = await SectionAsync("Calendar");

		await _menu.MoveSectionAsync(_siteId, calendar.Id, up: true);

		Assert.Equal(["Calendar", "News"], (await _menu.ListForEditingAsync(_siteId)).Take(2).Select(s => s.Title));
	}

	[Fact]
	public async Task Pages_get_unique_addresses_in_their_section()
	{
		var help = await SectionAsync("GetInvolved");

		await AddPageAsync(help.Id, "Volunteer!");
		await AddPageAsync(help.Id, "Volunteer");

		var section = await SectionAsync("GetInvolved");
		Assert.Equal(["volunteer", "volunteer-2"], section.Pages.Select(p => p.Slug));
	}

	[Fact]
	public async Task Pages_cant_go_in_built_in_sections()
	{
		var news = await SectionAsync("News");

		var result = await _menu.SavePageAsync(_siteId, new SitePageEdit { SectionId = news.Id, Title = "Hello", Body = "x" }, null);

		Assert.False(result.Success);
	}

	[Fact]
	public async Task Visitors_see_public_pages_only_and_members_pages_are_always_members_only()
	{
		var help = await SectionAsync("GetInvolved");
		var members = await SectionAsync("Members");
		await AddPageAsync(help.Id, "Open to all");
		await AddPageAsync(help.Id, "Board notes", ContentVisibility.Members);
		await AddPageAsync(members.Id, "Minutes", ContentVisibility.Public);

		var visitor = await _menu.GetMenuAsync(_siteId, isMember: false);
		var member = await _menu.GetMenuAsync(_siteId, isMember: true);

		Assert.Equal(["Open to all"], visitor.Single(m => m.Section.Key == "GetInvolved").Pages.Select(p => p.Title));
		Assert.Empty(visitor.Single(m => m.Section.Key == "Members").Pages);
		Assert.Equal(2, member.Single(m => m.Section.Key == "GetInvolved").Pages.Count);
		Assert.Equal(ContentVisibility.Members, (await SectionAsync("Members")).Pages.Single().Visibility);
	}

	[Fact]
	public async Task A_page_cant_be_read_or_deleted_from_another_site()
	{
		var help = await SectionAsync("GetInvolved");
		var id = await AddPageAsync(help.Id, "Volunteer");
		var other = _db.AddSite("Other School").Id;

		Assert.Null(await _menu.GetPageAsync(other, id));
		Assert.False(await _menu.DeletePageAsync(other, id));
		Assert.NotNull(await _menu.GetPageAsync(_siteId, id));
	}

	[Fact]
	public async Task Old_good_to_know_and_get_involved_posts_become_pages()
	{
		using (var db = _db.CreateContext())
		{
			db.SiteContentItems.Add(new SiteContentItem
			{
				SiteId = _siteId, Kind = ContentKind.GoodToKnow, Title = "School hours", Summary = "8 to 3.",
			});
			db.SiteContentItems.Add(new SiteContentItem
			{
				SiteId = _siteId, Kind = ContentKind.GetInvolved, Title = "Join", Summary = "Be a member.",
				LinkUrl = "https://example.org/join", LinkLabel = "Join now",
			});
			db.SiteContentItems.Add(new SiteContentItem { SiteId = _siteId, Kind = ContentKind.Newsletter, Title = "Weekly" });
			db.SaveChanges();
		}

		Assert.Equal(2, await _menu.MoveLegacyPostsAsync());
		Assert.Equal(0, await _menu.MoveLegacyPostsAsync());

		var join = (await SectionAsync("GetInvolved")).Pages.Single();
		Assert.Equal(("Join", "Be a member.\n\n[Join now](https://example.org/join)"), (join.Title, join.Body));
		Assert.Equal("School hours", (await SectionAsync("GoodToKnow")).Pages.Single().Title);
		using var check = _db.CreateContext();
		Assert.Equal(["Weekly"], check.SiteContentItems.Select(i => i.Title));
	}

	// ---- Home page boxes ---------------------------------------------------

	[Fact]
	public async Task Home_boxes_show_on_the_home_page_and_never_in_the_menu()
	{
		var home = (await _menu.ListForEditingAsync(_siteId)).Single(s => s.Kind == SectionKind.Home);
		await AddPageAsync(home.Id, "School hours");
		await AddPageAsync(home.Id, "Board only", ContentVisibility.Members);

		var menu = await _menu.GetMenuAsync(_siteId, isMember: true);

		Assert.DoesNotContain(menu, m => m.Section.Kind == SectionKind.Home);
		Assert.Equal(["School hours"], (await _menu.GetHomeBoxesAsync(_siteId, isMember: false)).Select(b => b.Title));
		Assert.Equal(2, (await _menu.GetHomeBoxesAsync(_siteId, isMember: true)).Count);
		Assert.Equal("/", SiteMenuService.HrefOf(home, (await _menu.GetHomeBoxesAsync(_siteId, true))[0]));
		Assert.False(SiteMenuService.HasOwnPage(SectionKind.Home));
	}

	[Fact]
	public async Task A_site_made_before_home_boxes_gets_the_section_and_keeps_its_menu()
	{
		await _menu.ListForEditingAsync(_siteId);
		await _menu.SaveSectionAsync(_siteId, new SiteSectionEdit { Title = "Home" });   // takes "home-2"
		using (var db = _db.CreateContext())
		{
			db.SiteSections.RemoveRange(db.SiteSections.Where(s => s.Kind == SectionKind.Home));
			db.SiteSections.Single(s => s.Title == "Home").Slug = "home";
			db.SaveChanges();
		}

		var sections = await _menu.ListForEditingAsync(_siteId);

		Assert.Equal(9, sections.Count);
		var box = sections.Single(s => s.Kind == SectionKind.Home);
		Assert.Equal(("home-2", false), (box.Slug, box.ShowInMenu));
	}

	[Fact]
	public async Task The_home_section_stays_out_of_the_menu_and_out_of_moves()
	{
		var home = (await _menu.ListForEditingAsync(_siteId)).Single(s => s.Kind == SectionKind.Home);
		var news = await SectionAsync("News");

		await _menu.SaveSectionAsync(_siteId, new SiteSectionEdit { Id = home.Id, Title = "Boxes", ShowInMenu = true });
		await _menu.MoveSectionAsync(_siteId, news.Id, up: false);

		var after = await _menu.ListForEditingAsync(_siteId);
		Assert.False(after.Single(s => s.Kind == SectionKind.Home).ShowInMenu);
		Assert.Equal(["Calendar", "News"], after.Where(s => s.Kind != SectionKind.Home).Take(2).Select(s => s.Title));
	}

	[Fact]
	public async Task Suggested_boxes_come_from_the_type_until_the_group_makes_them()
	{
		var orgId = _db.OrganizationFor(_siteId);
		var typeId = _db.TypeOf(orgId);
		var other = _db.AddOrganizationType("League").TypeId;
		using (var db = _db.CreateContext())
		{
			db.TypeHomeBoxes.Add(new TypeHomeBox { OrganizationTypeId = typeId, Key = "SchoolHours", Title = "School hours", SortOrder = 10 });
			db.TypeHomeBoxes.Add(new TypeHomeBox { OrganizationTypeId = typeId, Key = "SpiritWear", Title = "Spirit wear", SortOrder = 20 });
			db.TypeHomeBoxes.Add(new TypeHomeBox { OrganizationTypeId = other, Key = "PracticeField", Title = "Practice field" });
			db.SaveChanges();
		}
		var home = (await _menu.ListForEditingAsync(_siteId)).Single(s => s.Kind == SectionKind.Home);

		Assert.Equal(["SchoolHours", "SpiritWear"], (await _menu.SuggestedBoxesAsync(_siteId)).Select(b => b.Key));

		await _menu.SavePageAsync(_siteId, new SitePageEdit { SectionId = home.Id, Title = "Our hours", Body = "9 to 4", Key = "SchoolHours" }, null);

		Assert.Equal(["SpiritWear"], (await _menu.SuggestedBoxesAsync(_siteId)).Select(b => b.Key));
		Assert.Empty(await _menu.SuggestedBoxesAsync(_db.AddSite("No group").Id));
	}

	[Fact]
	public async Task A_type_suggests_each_box_once_and_its_key_survives_a_rename()
	{
		var typeId = _db.AddOrganizationType("Booster").TypeId;
		var boxes = new TypeHomeBoxService(_db.Factory);

		Assert.Null(await boxes.SaveAsync(typeId, new TypeHomeBoxEdit { Title = "School hours", Example = "Student hours: 9 to 4" }));
		Assert.NotNull(await boxes.SaveAsync(typeId, new TypeHomeBoxEdit { Title = "School Hours!" }));
		var box = Assert.Single(await boxes.ListAsync(typeId)).Box;
		Assert.Null(await boxes.SaveAsync(typeId, new TypeHomeBoxEdit { Id = box.Id, Title = "Hours" }));

		var renamed = Assert.Single(await boxes.ListAsync(typeId)).Box;
		Assert.Equal(("SchoolHours", "Hours"), (renamed.Key, renamed.Title));
	}

	[Fact]
	public async Task A_section_of_pages_keeps_its_also_edited_by_roles_and_built_in_ones_never_get_any()
	{
		var help = await SectionAsync("GetInvolved");
		var news = await SectionAsync("News");
		Guid a = Guid.NewGuid(), b = Guid.NewGuid();

		await _menu.SaveSectionAsync(_siteId, new SiteSectionEdit { Id = help.Id, Title = help.Title, ShowInMenu = true, EditorRoleIds = [b, a, a] });
		await _menu.SaveSectionAsync(_siteId, new SiteSectionEdit { Id = news.Id, Title = news.Title, ShowInMenu = true, EditorRoleIds = [a] });
		Assert.Equal(new[] { a, b }.Order(), (await SectionAsync("GetInvolved")).EditorRoleIds().Order());
		Assert.Empty((await SectionAsync("News")).EditorRoleIds());

		// Saving without the list leaves it alone.
		await _menu.SaveSectionAsync(_siteId, new SiteSectionEdit { Id = help.Id, Title = "Help out", ShowInMenu = true });
		Assert.Equal(2, (await SectionAsync("GetInvolved")).EditorRoleIds().Count);
	}

	[Fact]
	public async Task Website_rights_come_from_the_actions_and_each_sections_own_editors()
	{
		var editor = Guid.NewGuid();
		var help = await SectionAsync("GetInvolved");
		await _menu.SaveSectionAsync(_siteId, new SiteSectionEdit { Id = help.Id, Title = help.Title, ShowInMenu = true, EditorRoleIds = [editor] });
		var sections = await _menu.ListForEditingAsync(_siteId);
		SiteSection S(string key) => sections.Single(s => s.Key == key);

		var helper = new WebsiteRights(null, false, false, false, new HashSet<Guid> { editor });
		Assert.True(helper.CanEditPagesIn(S("GetInvolved")));
		Assert.False(helper.CanEditPagesIn(S("GoodToKnow")));
		Assert.False(helper.CanEditPagesIn(S(SiteSection.HomeKey)));
		Assert.True(helper.Any(sections));

		var boxes = new WebsiteRights(null, false, false, true, new HashSet<Guid>());
		Assert.True(boxes.CanEditPagesIn(S(SiteSection.HomeKey)));
		Assert.False(boxes.CanEditPagesIn(S("GetInvolved")));

		var pages = new WebsiteRights(null, false, true, false, new HashSet<Guid>());
		Assert.True(pages.CanEditPagesIn(S("GoodToKnow")));
		Assert.True(pages.CanEditPagesIn(S("Members")));
		Assert.False(pages.CanEditPagesIn(S("News")));
		Assert.False(pages.CanEditPagesIn(S(SiteSection.HomeKey)));

		Assert.False(WebsiteRights.None.Any(sections));
		Assert.False(new WebsiteRights(null, false, false, false, new HashSet<Guid> { Guid.NewGuid() }).Any(sections));
	}
}


public class PageMarkdownTests
{
	[Fact]
	public void Raw_html_is_shown_as_text()
	{
		var html = PageMarkdown.ToHtml("<script>alert(1)</script> <b onclick=\"x\">hi</b>");

		Assert.DoesNotContain("<script", html);
		Assert.DoesNotContain("<b ", html);
	}

	[Theory]
	[InlineData("[click](javascript:alert(1))")]
	[InlineData("[click](JavaScript:alert(1))")]
	[InlineData("[click](data:text/html,hi)")]
	[InlineData("<javascript:alert(1)>")]
	[InlineData("![x](javascript:alert(1))")]
	public void Unsafe_links_are_removed(string text) =>
		Assert.DoesNotContain("javascript:", PageMarkdown.ToHtml(text), StringComparison.OrdinalIgnoreCase);

	[Fact]
	public void Data_links_are_removed() =>
		Assert.DoesNotContain("data:", PageMarkdown.ToHtml("[click](data:text/html,hi)"));

	[Fact]
	public void A_link_alone_on_its_line_is_a_button_and_other_sites_open_in_a_new_tab()
	{
		var html = PageMarkdown.ToHtml("[Sign up](https://example.org/form)");

		Assert.Contains("class=\"page-button\"", html);
		Assert.Contains("target=\"_blank\"", html);
	}

	[Fact]
	public void A_link_in_a_sentence_is_not_a_button() =>
		Assert.DoesNotContain("page-button", PageMarkdown.ToHtml("Read [the rules](/about/rules) first."));

	[Fact]
	public void A_new_line_stays_a_new_line() =>
		Assert.Contains("<br", PageMarkdown.ToHtml("Student hours: 9 to 4\nOffice hours: 8 to 5"));

	[Fact]
	public void Headings_start_below_the_page_title()
	{
		var html = PageMarkdown.ToHtml("# Times");

		Assert.Contains("<h2", html);
		Assert.DoesNotContain("<h1", html);
	}

	[Fact]
	public void Attributes_cant_be_set_from_text() =>
		Assert.DoesNotMatch("<[^>]* on(click|mouseover)=", PageMarkdown.ToHtml("# Hi {onclick=\"alert(1)\"}\n\n[x](/a){onmouseover=y}"));
}
