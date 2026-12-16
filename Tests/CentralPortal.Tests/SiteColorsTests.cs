using SiteEngine.Entities;

namespace CentralPortal.Tests;

// A group's two colors (Site admin → Branding → Colors): the rest of the
// theme comes from them, and a color white text can't be read on gets a warning.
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
	public void A_light_main_color_is_warned_about_with_a_darker_one_to_try()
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

	[Fact]
	public void A_bright_main_color_can_have_black_menu_text()
	{
		// Bright red: white text doesn't read well enough on it, black does.
		Assert.True(SiteColors.SuitsDarkText("#ED1C24"));
		Assert.Contains("Use black menu text", SiteColors.CheckMain("#ED1C24"));
		Assert.Null(SiteColors.CheckMain("#ED1C24", darkText: true));

		var p = SiteColors.From("#ED1C24", "#2E86AB", darkText: true);

		Assert.Equal(SiteColors.DarkText, p.MenuText);
		Assert.Equal("#ED1C24", p.Footer1);
		// The lower footer strips keep white text, so they're dark enough for it.
		Assert.All([p.Footer2, p.Footer3, p.Footer4], f => Assert.True(SiteColors.ContrastWithWhite(f) >= SiteColors.MainMinContrast));
	}

	[Fact]
	public void Black_text_is_refused_on_a_dark_main_color()
	{
		Assert.False(SiteColors.SuitsDarkText("#1F3A5F"));
		Assert.NotNull(SiteColors.CheckMain("#1F3A5F", darkText: true));
		Assert.Equal(SiteColors.LightText, SiteColors.From("#1F3A5F", "#2E86AB").MenuText);
	}

	[Fact]
	public void A_site_takes_its_menu_text_from_whoever_sets_its_main_color()
	{
		var parent = new Site { FooterColor1 = "#ED1C24", MenuTextColor = SiteColors.DarkText };
		var follows = new Site { AncestorSites = [parent] };
		var own = new Site { FooterColor1 = "#1F3A5F", AncestorSites = [parent] };

		Assert.Equal(SiteColors.DarkText, follows.ResolvedMenuTextColor());
		Assert.Equal(SiteColors.LightText, own.ResolvedMenuTextColor());
		Assert.Equal(SiteColors.LightText, new Site().ResolvedMenuTextColor());
	}
}
