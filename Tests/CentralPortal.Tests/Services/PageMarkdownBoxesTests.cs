using WebApp.Services;

namespace CentralPortal.Tests.Services;

// A page's text: --- lines split it into boxes, and its headings get ids
// the page lists ("In this article").
public class PageMarkdownBoxesTests
{
	[Fact]
	public void A_line_of_dashes_starts_a_new_box()
	{
		var page = PageMarkdown.Render("# Hours\n\nSchool starts at 9:25.\n\n---\n\n# Supplies\n\nPencils.\n\n---\n\n---\n");

		Assert.Equal(2, page.Boxes.Count);
		Assert.Contains("9:25", page.Boxes[0]);
		Assert.Contains("Pencils", page.Boxes[1]);
		Assert.DoesNotContain("<hr", string.Concat(page.Boxes));
	}

	[Fact]
	public void Headings_get_ids_the_page_can_link_to()
	{
		var page = PageMarkdown.Render("# Bell Schedule\n\ntext\n\n## A *Day*\n\n# Bell Schedule\n\n### Too deep\n");

		Assert.Equal(
			[new("s-bell-schedule", "Bell Schedule", 2), new("s-a-day", "A Day", 3), new("s-bell-schedule-2", "Bell Schedule", 2)],
			page.Headings);
		Assert.Contains("<h2 id=\"s-bell-schedule\">", page.Boxes[0]);
		Assert.Contains("<h4 id=\"s-too-deep\">", page.Boxes[0]);
	}

	[Fact]
	public void One_piece_of_html_keeps_every_box()
	{
		var html = PageMarkdown.ToHtml("one\n\n---\n\ntwo");

		Assert.Contains("one", html);
		Assert.Contains("two", html);
	}

	[Fact]
	public void Two_equals_highlight_and_two_spaces_make_a_sub_item()
	{
		var html = PageMarkdown.ToHtml("Bring ==a water bottle==.\n\n- Supplies\n  - Pencils");

		Assert.Contains("<mark>a water bottle</mark>", html);
		Assert.Matches("<li>Supplies\\s*<ul>\\s*<li>Pencils</li>", html);
	}
}
