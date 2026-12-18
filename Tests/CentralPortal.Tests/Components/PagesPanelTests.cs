using Bunit;
using CentralPortal.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using SiteEngine.Tools;
using WebApp.Components.OrganizationPages.Admin;
using WebApp.Services;

namespace CentralPortal.Tests.Components;

// Menu & pages opened from a section on the website ("See the list"): that section only,
// until Show all sections.
public class PagesPanelTests : Bunit.TestContext
{
	private readonly TestDb _db = new();
	private readonly SiteMenuService _menu;
	private readonly Guid _siteId;

	public PagesPanelTests()
	{
		JSInterop.Mode = JSRuntimeMode.Loose;
		_menu = new SiteMenuService(_db.Factory, new SiteAddresses(new ToolRegistry([])));
		Services.AddSingleton(_menu);
		Services.AddSingleton(new RoleService(_db.Factory, new ToolRegistry([]), new CycleService(_db.Factory, TimeProvider.System)));
		_siteId = _db.AddSite().Id;
	}

	protected override void Dispose(bool disposing)
	{
		base.Dispose(disposing);
		if (disposing)
			_db.Dispose();
	}

	private async Task<Guid> AddPage(string sectionKey, string title)
	{
		var section = (await _menu.ListForEditingAsync(_siteId)).Single(s => s.Key == sectionKey);
		var result = await _menu.SavePageAsync(_siteId, new SitePageEdit { SectionId = section.Id, Title = title, Body = "Text" }, null);
		Assert.True(result.Success, result.Error);
		return section.Id;
	}

	private static readonly WebsiteRights Admin = new(null, EditMenu: true, EditAllPages: true, EditHomeBoxes: true, new HashSet<Guid>());

	[Fact]
	public async Task See_the_list_shows_one_section_until_show_all()
	{
		var goodToKnow = await AddPage("GoodToKnow", "Bell schedule");
		await AddPage("About", "Our board");

		var cut = RenderComponent<PagesPanel>(p => p
			.Add(x => x.SiteId, _siteId)
			.Add(x => x.Rights, Admin)
			.Add(x => x.OnlySection, goodToKnow));
		cut.WaitForState(() => cut.Markup.Contains("Bell schedule"));

		Assert.Contains("Showing <strong>Good to Know</strong> only.", cut.Markup);
		Assert.DoesNotContain("Our board", cut.Markup);

		cut.FindAll("button").Single(b => b.TextContent == "Show all sections").Click();

		// Every section is listed, its pages hidden, except the one just looked at.
		Assert.DoesNotContain("only.", cut.Markup);
		Assert.Contains("Bell schedule", cut.Markup);
		Assert.DoesNotContain("Our board", cut.Markup);
		cut.Find("#pages-expand-all").Click();
		Assert.Contains("Our board", cut.Markup);

		// A redraw from Site admin with the same address keeps all sections showing.
		cut.SetParametersAndRender(p => p.Add(x => x.OnlySection, goodToKnow));
		Assert.Contains("Our board", cut.Markup);
	}

	[Fact]
	public async Task Sections_start_hidden_and_open_one_at_a_time_or_all_at_once()
	{
		await AddPage("GoodToKnow", "Bell schedule");
		await AddPage("About", "Our board");

		var cut = RenderComponent<PagesPanel>(p => p.Add(x => x.SiteId, _siteId).Add(x => x.Rights, Admin));
		cut.WaitForState(() => cut.Markup.Contains("Find a page"));

		Assert.DoesNotContain("Bell schedule", cut.Markup);
		Assert.DoesNotContain("Our board", cut.Markup);

		cut.Find("button[aria-label=\"Show Good to Know's pages\"]").Click();
		Assert.Contains("Bell schedule", cut.Markup);
		Assert.DoesNotContain("Our board", cut.Markup);

		cut.Find("#pages-expand-all").Click();
		Assert.Contains("Our board", cut.Markup);
		cut.Find("#pages-hide-all").Click();
		Assert.DoesNotContain("Bell schedule", cut.Markup);

		// Finding a page shows it, folded or not.
		cut.Find("#page-filter").Input("board");
		Assert.Contains("Our board", cut.Markup);
	}
}
