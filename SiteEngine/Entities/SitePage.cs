using System.Text;
using SiteEngine.Enums;

namespace SiteEngine.Entities;

// One standing page of a group's website, in one of its menu sections
// (SiteSection): "Hours" and "Dress Code" under Good to Know, "Soccer" under
// Sports. It's listed on its section's page (and in a menu drop-down if
// the section turns that on). Unlike a SiteContentItem (a post
// with dates that goes away), a page stays until someone changes it;
// LastReviewedOn shows when it was last checked, so stale pages stand out
// each year.
//
// Body is simple formatting (Markdown) with raw HTML off, rendered by
// PageMarkdown: headings, lists, links, images, and a link alone on its line
// as a button. Served at /{section slug}/{Slug}.
public class SitePage
{
	public Guid Id { get; set; } = Guid.NewGuid();

	// Its section's site, kept on the page too so every read is scoped to the
	// site (a plain column: the page goes when its section goes).
	public Guid SiteId { get; set; }

	public Guid SectionId { get; set; }
	public SiteSection Section { get; set; } = null!;

	// Unique within its section, lower case, e.g. "bell-schedule".
	public string Slug { get; set; } = string.Empty;

	public string Title { get; set; } = string.Empty;

	// The suggestion it was made from (a TypeHomeBox's Key, "SchoolHours"), so
	// that suggestion isn't offered again. Null for a page made from scratch.
	public string? Key { get; set; }

	// One line for the section's list of pages.
	public string? Summary { get; set; }

	public string Body { get; set; } = string.Empty;

	public ContentVisibility Visibility { get; set; } = ContentVisibility.Public;
	public int SortOrder { get; set; }
	public DateOnly? LastReviewedOn { get; set; }

	public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
	public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
	public string? UpdatedByIdentityUserId { get; set; }

	// "Backpacks / Lockers & Textbooks" -> "backpacks-lockers-textbooks".
	public static string SlugFrom(string title)
	{
		var slug = new StringBuilder();
		foreach (var c in title.Trim().ToLowerInvariant())
		{
			if (char.IsAsciiLetterOrDigit(c))
				slug.Append(c);
			else if (slug.Length > 0 && slug[^1] != '-')
				slug.Append('-');
		}
		var text = slug.ToString().Trim('-');
		if (text.Length > 80)
			text = text[..80].Trim('-');
		return text.Length == 0 ? "page" : text;
	}
}
