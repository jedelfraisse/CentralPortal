using WebApp.Services;

namespace CentralPortal.Tests.Services;

// "{width=40}" after a picture sizes it; nothing else written in braces
// reaches the page.
public class PageMarkdownPictureSizeTests
{
	[Fact]
	public void A_picture_keeps_a_width_and_height_in_pixels()
	{
		var html = PageMarkdown.ToHtml("| App |\n|---|\n| ![ParentVUE logo](/uploads/page-images/a.png){width=40 height=40} **ParentVUE** |");

		Assert.Contains("<img src=\"/uploads/page-images/a.png\"", html);
		Assert.Contains("width=\"40\"", html);
		Assert.Contains("height=\"40\"", html);
		Assert.DoesNotContain("{", html);
	}

	[Theory]
	[InlineData("![x](/a.png){onerror=alert(1)}", "onerror")]
	[InlineData("![x](/a.png){style=\"position:fixed\"}", "style")]
	[InlineData("![x](/a.png){width=99999}", "width")]
	[InlineData("![x](/a.png){width=40px}", "width")]
	[InlineData("![x](/a.png){#top .big}", "class")]
	[InlineData("See [the menu](https://example.org){.icon} today", "class")]
	[InlineData("[Open](https://example.org){onclick=alert(1)}", "onclick")]
	[InlineData("# Title {.x data-y=1}", "data-y")]
	[InlineData("Hello {onmouseover=alert(1)}\n\nThere", "onmouseover")]
	public void Nothing_else_written_in_braces_reaches_the_page(string text, string attribute)
	{
		var html = PageMarkdown.ToHtml(text);

		Assert.DoesNotContain(attribute + "=\"", html);
	}

	[Fact]
	public void Headings_still_get_their_own_ids_and_lone_links_their_button()
	{
		var html = PageMarkdown.ToHtml("# Lunch {#mine}\n\n[Open the menu](https://example.org)");

		Assert.Contains("<h2 id=\"s-lunch", html);
		Assert.DoesNotContain("id=\"mine\"", html);
		Assert.Contains("class=\"page-button\"", html);
	}

	[Fact]
	public void A_picture_can_take_our_own_classes_and_no_others()
	{
		var html = PageMarkdown.ToHtml("![Ms. Lee](/uploads/page-images/lee.png){.small .Right .round .page-button .shake}");

		Assert.Contains("class=\"pic-small pic-right pic-round\"", html);
		Assert.DoesNotContain("page-button", html);
		Assert.DoesNotContain("shake", html);
	}

	[Theory]
	[InlineData("{.left .right}", "pic-right")]
	[InlineData("{.right .left .round}", "pic-left pic-round")]
	[InlineData("{.small .large .center}", "pic-large pic-center")]
	[InlineData("{.icon .icon}", "pic-icon")]
	[InlineData("{.icon .logo}", "pic-logo")]
	public void A_picture_gets_one_size_and_one_place_the_last_written(string braces, string classes)
	{
		var html = PageMarkdown.ToHtml("![x](/a.png)" + braces);

		Assert.Contains("class=\"" + classes + "\"", html);
	}
}
