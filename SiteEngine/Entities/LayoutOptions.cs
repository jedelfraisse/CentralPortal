namespace SiteEngine.Entities;

// The choices each layout offers (md/GroupsAndBusinesses.md, "Layout options"):
// a fixed list in code, so a theme can arrange a page (its hero, a status bar,
// what comes first) without carrying any HTML. A theme's theme.json picks
// values; a group can change them on Site admin → Branding → Look. A new
// option is a small change here and in the layout's markup and CSS.
public static class LayoutOptions
{
	public sealed record Choice(string Value, string Label);

	public sealed record Option(string Key, string Name, string Default, IReadOnlyList<Choice> Choices)
	{
		public bool Allows(string? value) => Choices.Any(c => c.Value == value);
	}

	public const string Hero = "hero";
	public const string HeroHeight = "heroHeight";
	public const string StatusBar = "statusBar";
	public const string MainButton = "mainButton";
	public const string First = "first";
	public const string MenuStyle = "menuStyle";
	public const string SideColumn = "sideColumn";

	private static readonly Option MenuStyleOption = new(MenuStyle, "Menu style", "bar",
		[new("bar", "A solid bar"), new("pills", "Rounded buttons"), new("underline", "Underlined")]);

	public static readonly IReadOnlyList<Option> Storefront =
	[
		new(Hero, "Top of the home page", "plain",
			[new("plain", "Plain color"), new("photo-behind", "Photo behind the name"), new("photo-beside", "Photo beside the name"), new("none", "None")]),
		new(HeroHeight, "Height of the top", "short", [new("short", "Short"), new("tall", "Tall")]),
		new(StatusBar, "Bar under the header", "off", [new("off", "Off"), new("hours", "Your hours")]),
		new(MainButton, "Main button (like Check in)", "both",
			[new("both", "In the header and on the home page"), new("header", "In the header only"), new("hero", "On the home page only")]),
		new(First, "First on the home page", "facts",
			[new("facts", "Hours, where we are, reach us"), new("boxes", "Your boxes (like Where to park)"), new("articles", "Articles (like Good to Know)")]),
		MenuStyleOption,
	];

	public static readonly IReadOnlyList<Option> Community =
	[
		new(SideColumn, "Side column on the home page", "right", [new("right", "On the right"), new("left", "On the left")]),
		MenuStyleOption,
	];

	public static IReadOnlyList<Option> For(string? layout) =>
		SiteLayouts.Resolve(layout) == SiteLayouts.Storefront ? Storefront : Community;

	// Each option's value: the site's choice, else the theme's, else the
	// layout's default. Values a layout doesn't offer are ignored.
	public static IReadOnlyDictionary<string, string> Resolve(
		string? layout, IReadOnlyDictionary<string, string>? theme, IReadOnlyDictionary<string, string>? site) =>
		For(layout).ToDictionary(o => o.Key, o =>
			site?.GetValueOrDefault(o.Key) is { } s && o.Allows(s) ? s
			: theme?.GetValueOrDefault(o.Key) is { } t && o.Allows(t) ? t
			: o.Default);

	// Why these values don't fit the layout, or null when they do.
	public static string? Check(string? layout, IReadOnlyDictionary<string, string>? values)
	{
		if (values is null)
			return null;
		var options = For(layout);
		foreach (var (key, value) in values)
		{
			var option = options.FirstOrDefault(o => o.Key == key);
			if (option is null)
				return $"The {SiteLayouts.Resolve(layout)} layout has no option \"{key}\". It offers: {string.Join(", ", options.Select(o => o.Key))}.";
			if (!option.Allows(value))
				return $"\"{value}\" isn't a choice for {key}. Choose one of: {string.Join(", ", option.Choices.Select(c => c.Value))}.";
		}
		return null;
	}
}
