using WebApp.Services;

namespace CentralPortal.Tests.Services;

// Tabs in page text, in Markdig's custom container syntax: ::::tabs around :::tab Name
// blocks (the outer fence needs more colons, since a bare ::: closes everything with
// three). Drawn so they read without script, safe, and leaving other text as it was.
public class PageMarkdownTabsTests
{
	private const string BellSchedule = """
		::::tabs
		:::tab 6th Grade
		| Period | Time |
		|---|---|
		| 1 | 9:25 |
		:::
		:::tab 7th Grade
		- Lunch at **11:30**
		:::
		::::
		""";

	[Fact]
	public void Each_tab_is_a_named_section_with_its_formatting_inside_one_group()
	{
		var html = PageMarkdown.ToHtml(BellSchedule);

		Assert.Contains("<div class=\"page-tabs\" id=\"pt1\">", html);
		Assert.Contains("<section class=\"page-tab\" id=\"pt1-6th-grade\">", html);
		Assert.Contains("<h3 class=\"page-tab-title\">6th Grade</h3>", html);
		Assert.Contains("<table>", html);
		Assert.Contains("<section class=\"page-tab\" id=\"pt1-7th-grade\">", html);
		Assert.Contains("<strong>11:30</strong>", html);
		Assert.True(html.IndexOf("<table>", StringComparison.Ordinal) < html.IndexOf("pt1-7th-grade", StringComparison.Ordinal));
	}

	[Fact]
	public void With_three_colons_outside_too_the_first_close_ends_the_group()
	{
		// Markdig's rule, and why the help says four colons around the tabs.
		var html = PageMarkdown.ToHtml(":::tabs\n:::tab A\none\n:::\n:::tab B\ntwo\n:::\n:::\n");

		Assert.Contains("id=\"pt1-a\"", html);
		Assert.DoesNotContain("id=\"pt1-b\"", html);
	}

	[Fact]
	public void Two_groups_on_a_page_get_their_own_ids_even_in_different_boxes()
	{
		var page = PageMarkdown.Render(BellSchedule + "\n\n---\n\n" + BellSchedule);

		Assert.Equal(2, page.Boxes.Count);
		Assert.Contains("id=\"pt1-6th-grade\"", page.Boxes[0]);
		Assert.Contains("id=\"pt2-6th-grade\"", page.Boxes[1]);
	}

	[Fact]
	public void A_line_of_dashes_inside_a_tab_stays_in_the_tab()
	{
		var page = PageMarkdown.Render("::::tabs\n:::tab A\none\n\n---\n\ntwo\n:::\n::::\n");

		Assert.Single(page.Boxes);
		Assert.Contains("<hr />", page.Boxes[0]);
	}

	[Fact]
	public void A_tab_without_a_name_is_numbered_and_names_are_escaped()
	{
		var html = PageMarkdown.ToHtml("::::tabs\n:::tab\none\n:::\n:::tab <b onclick=\"x\">Two</b>\ntwo\n:::\n::::\n");

		Assert.Contains(">Tab 1</h3>", html);
		Assert.DoesNotContain("<b onclick", html);
		Assert.Contains("&lt;b onclick=&quot;x&quot;&gt;Two&lt;/b&gt;", html);
	}

	[Fact]
	public void Other_containers_never_set_a_class_or_attribute()
	{
		var html = PageMarkdown.ToHtml(":::modal show d-block\" onclick=\"alert(1)\nhello\n:::\n");

		Assert.Equal("<p>hello</p>\n", html);
	}

	[Fact]
	public void Tab_names_are_not_listed_in_this_article()
	{
		var page = PageMarkdown.Render("# Bell schedule\n\n" + BellSchedule + "\n\n# After school\n");

		Assert.Equal(["Bell schedule", "After school"], page.Headings.Select(h => h.Text));
	}

	[Theory]
	[InlineData("Time::10:30", "<p>Time::10:30</p>\n")]
	[InlineData("a ::word:: here", "<p>a ::word:: here</p>\n")]
	public void Text_with_colons_reads_as_before(string text, string html) =>
		Assert.Equal(html, PageMarkdown.ToHtml(text));
}
