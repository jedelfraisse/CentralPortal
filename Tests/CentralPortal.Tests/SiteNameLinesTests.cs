using SiteEngine.Entities;

namespace CentralPortal.Tests;

// The masthead shows a site's name on one line, or on two where the group
// chose to break it (Site admin → Branding).
public class SiteNameLinesTests
{
	[Theory]
	[InlineData(null, new[] { "Virginia Beach Council of PTAs" })]
	[InlineData(3, new[] { "Virginia Beach Council", "of PTAs" })]
	[InlineData(1, new[] { "Virginia", "Beach Council of PTAs" })]
	// A break the name no longer has room for (renamed shorter) is one line.
	[InlineData(5, new[] { "Virginia Beach Council of PTAs" })]
	[InlineData(0, new[] { "Virginia Beach Council of PTAs" })]
	public void Name_reads_on_the_lines_chosen(int? breakAfter, string[] expected)
	{
		var site = new Site { SiteName = "Virginia Beach Council of PTAs", NameBreakAfter = breakAfter };
		Assert.Equal(expected, site.NameLines());
	}

	[Fact]
	public void A_shorter_name_at_the_top_replaces_the_full_one_there_only()
	{
		var site = new Site { SiteName = "Bayside Elementary School Parent Teacher Association", HeaderName = " Bayside Elementary PTA ", NameBreakAfter = 2 };

		Assert.Equal(["Bayside Elementary", "PTA"], site.NameLines());
		Assert.Equal("Bayside Elementary School Parent Teacher Association", site.SiteName);
		Assert.Equal(site.SiteName, new Site { SiteName = site.SiteName, HeaderName = "  " }.NameAtTop);
	}
}
