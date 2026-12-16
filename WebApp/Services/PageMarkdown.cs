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
// "Office hours: ...").
public static class PageMarkdown
{
	private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
		.UseEmphasisExtras()
		.UseListExtras()
		.UsePipeTables()
		.UseAutoLinks()
		.UseSoftlineBreakAsHardlineBreak()
		.DisableHtml()
		.Build();

	public static string ToHtml(string? text)
	{
		if (string.IsNullOrWhiteSpace(text))
			return string.Empty;

		var document = Markdown.Parse(text, Pipeline);

		foreach (var heading in document.Descendants<HeadingBlock>())
			heading.Level = Math.Min(6, heading.Level + 1);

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

		using var writer = new StringWriter();
		var renderer = new HtmlRenderer(writer);
		Pipeline.Setup(renderer);
		renderer.Render(document);
		writer.Flush();
		return writer.ToString();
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
