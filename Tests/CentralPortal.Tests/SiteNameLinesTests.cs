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
}
