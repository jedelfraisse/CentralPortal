using SiteEngine.Entities;

namespace CentralPortal.Tests;

// A group's two colors (Site admin → Branding → Colors): the rest of the
// theme comes from them, and a color white text can't be read on is refused.
public class SiteColorsTests
{
	[Theory]
	[InlineData("#1f3a5f", "#1F3A5F")]
	[InlineData("1F3A5F", "#1F3A5F")]
	[InlineData("#13a", "#1133AA")]
	[InlineData("blue", null)]
	[InlineData("", null)]
	public void Codes_are_read_the_same_way(string input, string? expected) =>
		Assert.Equal(expected, SiteColors.Normalize(input));

	[Fact]
	public void The_default_colors_pass()
	{
		Assert.Null(SiteColors.CheckMain(SiteThemeDefaults.FooterColor1));
		Assert.Null(SiteColors.CheckAccent(SiteThemeDefaults.AccentColor));
	}

	[Fact]
	public void A_light_main_color_is_refused_with_a_darker_one_to_try()
	{
		var problem = SiteColors.CheckMain("#FFCC00");

		Assert.NotNull(problem);
		var suggestion = SiteColors.DarkenUntil("#FFCC00", SiteColors.MainMinContrast);
		Assert.Contains(suggestion, problem);
		Assert.True(SiteColors.ContrastWithWhite(suggestion) >= SiteColors.MainMinContrast);
	}

	[Fact]
	public void The_footer_darkens_toward_the_bottom()
	{
		var p = SiteColors.From("#1F3A5F", "#2E86AB");

		Assert.Equal("#1F3A5F", p.Primary);
		Assert.Equal("#1F3A5F", p.Footer1);
		Assert.Equal("#2E86AB", p.Accent);
		var contrasts = new[] { p.Footer1, p.Footer2, p.Footer3, p.Footer4 }.Select(SiteColors.ContrastWithWhite).ToList();
		Assert.Equal(contrasts.OrderBy(c => c), contrasts);
	}
}
