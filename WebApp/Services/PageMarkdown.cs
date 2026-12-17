using System.Net;
using Markdig;
using Markdig.Extensions.CustomContainers;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace WebApp.Services;

// Turns a website page's text (SitePage.Body, simple formatting) into HTML
// that's safe to show: group volunteers write it, so raw HTML is off, only
// web, email and phone links and web images are kept. Markdig's generic
// attributes are on only for pictures: a width or height in pixels,
// "![Logo](url){width=40}", and our own picture classes, "{.icon}" or
// "{.small .right}" (PictureClasses, styled in app.css as "pic-*"). Every
// other attribute written in the text is dropped. Headings move down one level (the
// page title is the h1). A link alone on its own line becomes a button
// ("Open the FAQ slides"); links to other sites open in a new tab. A new
// line stays a new line, as volunteers expect ("Student hours: ...", then
// "Office hours: ..."). A line of --- starts a new box: the page shows its
// text as several boxes instead of one big one. Headings get an id, so the
// page can list them ("In this article"). Tabs use Markdig's own custom
// containers (see TabsExtension): a "::::tabs" block of ":::tab Name" blocks.
public static class PageMarkdown
{
	// One heading the page can link to: its id, its text, and its level
	// (2 for "# ", 3 for "## ", after moving down one).
	public sealed record Heading(string Id, string Text, int Level);

	// A page's text as its boxes (HTML each) and its headings.
	public sealed record RenderedPage(IReadOnlyList<string> Boxes, IReadOnlyList<Heading> Headings);

	private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
		.UseEmphasisExtras()
		.UseListExtras()
		.UsePipeTables()
		.UseAutoLinks()
		.UseSoftlineBreakAsHardlineBreak()
		.Use<TabsExtension>()
		.UseGenericAttributes() // Markdig wants it last; see KeepOnlyPictureSizes
		.DisableHtml()
		.Build();

	// All of it as one piece of HTML (previews, home page boxes), the boxes
	// one after another.
	public static string ToHtml(string? text) => string.Concat(Render(text).Boxes);

	public static RenderedPage Render(string? text)
	{
		if (string.IsNullOrWhiteSpace(text))
			return new([], []);

		var document = Markdown.Parse(text, Pipeline);
		KeepOnlyPictureSizes(document);

		var headings = new List<Heading>();
		var ids = new HashSet<string>();
		foreach (var heading in document.Descendants<HeadingBlock>())
		{
			heading.Level = Math.Min(6, heading.Level + 1);
			var headingText = PlainText(heading.Inline);
			if (headingText.Length == 0)
				continue;
			var id = UniqueId(headingText, ids);
			heading.GetAttributes().Id = id;
			if (heading.Level <= 3)
				headings.Add(new(id, headingText, heading.Level));
		}

		foreach (var link in document.Descendants<LinkInline>().ToList())
		{
			if (!IsSafe(link.Url, link.IsImage))
			{
				link.Url = link.IsImage ? string.Empty : "#";
				continue;
			}
			if (!link.IsImage && IsExternal(link.Url))
			{
				link.GetAttributes().AddProperty("target", "_blank");
				link.GetAttributes().AddProperty("rel", "noopener noreferrer");
			}
		}

		// <address> autolinks too: <javascript:...> must not survive.
		foreach (var auto in document.Descendants<AutolinkInline>())
			if (!auto.IsEmail && !IsSafe(auto.Url, isImage: false))
				auto.Url = "#";

		// A paragraph that is just one link reads as a button.
		foreach (var paragraph in document.Descendants<ParagraphBlock>())
			if (paragraph.Inline?.FirstChild is LinkInline { IsImage: false } only && only.NextSibling is null)
				only.GetAttributes().AddClass("page-button");

		// Each run of blocks between --- lines is a box; empty ones are dropped.
		// (A --- inside a tab is a line in that tab: only the page's own blocks split.)
		var boxes = new List<string>();
		var group = new List<Block>();
		var tabs = new TabsRenderer();   // shared by the boxes, so each tab group's id is unique on the page
		void Flush()
		{
			if (group.Count == 0)
				return;
			using var writer = new StringWriter();
			var renderer = new HtmlRenderer(writer);
			Pipeline.Setup(renderer);
			renderer.ObjectRenderers.Insert(0, tabs);
			foreach (var block in group)
				renderer.Render(block);
			writer.Flush();
			boxes.Add(writer.ToString());
			group.Clear();
		}
		foreach (var block in document)
		{
			if (block is ThematicBreakBlock)
				Flush();
			else
				group.Add(block);
		}
		Flush();

		return new(boxes, headings);
	}

	private static string PlainText(ContainerInline? inline) =>
		inline is null
			? string.Empty
			: string.Concat(inline.Descendants<LiteralInline>().Select(l => l.Content.ToString())).Trim();

	// "Bell Schedule" -> "bell-schedule", unique on the page, and prefixed so
	// it can't take an id the site itself uses.
	private static string UniqueId(string text, HashSet<string> used)
	{
		var slug = new string(text.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());
		slug = string.Join('-', slug.Split('-', StringSplitOptions.RemoveEmptyEntries));
		var id = "s-" + (slug.Length == 0 ? "section" : slug);
		var candidate = id;
		for (var n = 2; !used.Add(candidate); n++)
			candidate = $"{id}-{n}";
		return candidate;
	}

	// Web addresses and site paths; email and phone for links only.
	// The classes a picture may be given ("{.icon}"), drawn as "pic-" + name.
	public static readonly IReadOnlySet<string> PictureClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"icon", "logo", "small", "medium", "large", "left", "right", "center", "round",
	};

	// One size and one place: "{.left .right}" or "{.small .large}" keeps the
	// last one written.
	private static readonly string[][] PictureClassGroups =
	[
		["icon", "logo", "small", "medium", "large"],
		["left", "right", "center"],
	];

	private static IEnumerable<string> OnePerGroup(IEnumerable<string> written)
	{
		var names = written.Where(PictureClasses.Contains).Select(c => c.ToLowerInvariant()).ToList();
		return names
			.Where((name, i) =>
				PictureClassGroups.FirstOrDefault(g => g.Contains(name)) is not { } group
				|| !names.Skip(i + 1).Any(group.Contains))
			.Distinct();
	}

	// What "{...}" after something in the text may set: on a picture, its
	// width and height in pixels (1 to 2000) and the classes above; nothing
	// else, anywhere, so text can't add ids, styles, other classes or script
	// handlers. Runs before this class adds its own (heading ids, link
	// targets, buttons).
	private static void KeepOnlyPictureSizes(MarkdownDocument document)
	{
		foreach (var item in document.Descendants())
		{
			if (item.TryGetAttributes() is not { } written)
				continue;
			var kept = new HtmlAttributes();
			if (item is LinkInline { IsImage: true } && written.Properties is { } properties)
				foreach (var (name, value) in properties)
					if ((name == "width" || name == "height")
						&& int.TryParse(value, System.Globalization.NumberStyles.None, null, out var pixels)
						&& pixels is >= 1 and <= 2000)
						kept.AddProperty(name, pixels.ToString());
			if (item is LinkInline { IsImage: true } && written.Classes is { } classes)
				foreach (var name in OnePerGroup(classes))
					kept.AddClass("pic-" + name);
			item.SetAttributes(kept);
		}
	}

	public static bool IsSafe(string? url, bool isImage)
	{
		if (string.IsNullOrWhiteSpace(url))
			return false;
		url = url.Trim();
		if (url.StartsWith('/') && !url.StartsWith("//"))
			return true;
		if (url.StartsWith('#') && !isImage)
			return true;
		if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
			return false;
		return uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp
			|| (!isImage && (uri.Scheme == Uri.UriSchemeMailto || uri.Scheme == "tel"));
	}

	// Tabs, in Markdig's custom container syntax:
	//
	//   ::::tabs
	//   :::tab 6th Grade
	//   ...any formatting...
	//   :::
	//   :::tab 7th Grade
	//   ...
	//   :::
	//   ::::
	//
	// The outer fence has more colons than the tabs inside: a bare ::: closes
	// every open container with three. Only the block containers are used: Markdig's inline "::text::" part is
	// left out, so text with :: in it reads as before. Its own renderer is
	// replaced too (it made the word after ::: a CSS class, which text must
	// never set): see TabsRenderer.
	private sealed class TabsExtension : IMarkdownExtension
	{
		public void Setup(MarkdownPipelineBuilder pipeline)
		{
			if (!pipeline.BlockParsers.Contains<CustomContainerParser>())
				pipeline.BlockParsers.InsertBefore<ThematicBreakParser>(new CustomContainerParser());
		}

		public void Setup(MarkdownPipeline pipeline, IMarkdownRenderer renderer) { }
	}

	// Draws "::::tabs" as a group of tabs that reads well without script (each
	// tab's name as a heading over its text) and that wwwroot/page-tabs.js
	// turns into real tabs. Ids are ours ("pt1", "pt1-6th-grade"), names are
	// escaped text. Any other container (":::note", a stray ":::tab") shows its
	// text with no wrapper.
	private sealed class TabsRenderer : HtmlObjectRenderer<CustomContainer>
	{
		private int _groups;

		protected override void Write(HtmlRenderer renderer, CustomContainer container)
		{
			if (!Is(container, "tabs"))
			{
				renderer.WriteChildren(container);
				return;
			}

			var group = "pt" + ++_groups;
			var used = new HashSet<string>();
			var number = 0;
			renderer.EnsureLine();
			renderer.Write($"<div class=\"page-tabs\" id=\"{group}\">").WriteLine();
			foreach (var block in container)
			{
				if (block is not CustomContainer tab || !Is(tab, "tab"))
				{
					renderer.Write(block);
					continue;
				}
				number++;
				var name = string.IsNullOrWhiteSpace(tab.Arguments) ? $"Tab {number}" : tab.Arguments.Trim();
				var slug = new string(name.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());
				slug = string.Join('-', slug.Split('-', StringSplitOptions.RemoveEmptyEntries));
				var id = $"{group}-{(slug.Length == 0 ? "tab" : slug)}";
				for (var n = 2; !used.Add(id); n++)
					id = $"{group}-{(slug.Length == 0 ? "tab" : slug)}-{n}";
				renderer.Write($"<section class=\"page-tab\" id=\"{id}\">").WriteLine();
				renderer.Write($"<h3 class=\"page-tab-title\">{WebUtility.HtmlEncode(name)}</h3>").WriteLine();
				renderer.WriteChildren(tab);
				renderer.EnsureLine();
				renderer.Write("</section>").WriteLine();
			}
			renderer.Write("</div>").WriteLine();
		}

		private static bool Is(CustomContainer container, string name) =>
			string.Equals(container.Info?.Trim(), name, StringComparison.OrdinalIgnoreCase);
	}

	private static bool IsExternal(string? url) =>
		url is not null && (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase));
}
