using Markdig;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace WebApp.Services;

// Turns a website page's text (SitePage.Body, simple formatting) into HTML
// that's safe to show: group volunteers write it, so raw HTML is off, only
// web, email and phone links and web images are kept, and no extension that
// lets text set HTML attributes is used. Headings move down one level (the
// page title is the h1). A link alone on its own line becomes a button
// ("Open the FAQ slides"); links to other sites open in a new tab. A new
// line stays a new line, as volunteers expect ("Student hours: ...", then
// "Office hours: ..."). A line of --- starts a new box: the page shows its
// text as several boxes instead of one big one. Headings get an id, so the
// page can list them ("In this article").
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
		var boxes = new List<string>();
		var group = new List<Block>();
		void Flush()
		{
			if (group.Count == 0)
				return;
			using var writer = new StringWriter();
			var renderer = new HtmlRenderer(writer);
			Pipeline.Setup(renderer);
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

	private static bool IsExternal(string? url) =>
		url is not null && (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase));
}
