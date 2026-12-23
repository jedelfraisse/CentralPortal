using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Entities;
using SiteEngine.Enums;

namespace WebApp.Services;

// One field's settings for an Organization Type, merged with FastInfoFields' defaults.
public record FastInfoFieldSetting(
	string Key, string DefaultLabel, string Help, bool CardAllowed,
	string? Label, bool ShowOnProfile, bool ShowOnCard)
{
	public string EffectiveLabel => string.IsNullOrWhiteSpace(Label) ? DefaultLabel : Label.Trim();
}

// A community's own general information, as edited in Global Admin.
public record GeneralInfo(string? Address, string? Phone, string? ContactEmail, string? MeetingInfo, string? JoinUrl);

// One line of Fast info. IsButton: show a Visit button (websites, join link);
// otherwise Url, when set, makes the value itself a link (map, email, phone).
public record FastInfoItem(string Key, string Label, string Value, string? Url = null, bool IsButton = false)
{
	// Compact form for a directory card.
	public string CardText => Key switch
	{
		FastInfoFields.Level => Value,
		FastInfoFields.PartOf => $"{Label} {Value}",
		_ => $"{Label}: {Value}",
	};
}

public record CommunityLinkEdit(string Label, string Url, LinkKind Kind);

public record FastInfoView(IReadOnlyList<FastInfoItem> Items, string LinksLabel, IReadOnlyList<CommunityLink> Links)
{
	public bool IsEmpty => Items.Count == 0 && Links.Count == 0;
}

// "Fast info": the at-a-glance details on a community's public page and
// Community Directory card. What appears, in what order and under what name
// is set per Organization Type (OrganizationTypeInfoField); each community
// shows only the fields it actually has.
public class FastInfoService(IDbContextFactory<AppDbContext> dbFactory)
{
	private readonly IDbContextFactory<AppDbContext> _dbFactory = dbFactory;

	public const int MaxLabelLength = 100;

	// ---- Per-type settings -------------------------------------------------

	public async Task<List<FastInfoFieldSetting>> GetSettingsAsync(int organizationTypeId, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		var rows = await db.OrganizationTypeInfoFields
			.Where(f => f.OrganizationTypeId == organizationTypeId)
			.ToListAsync(cancellationToken);
		return Merge(rows);
	}

	// Saved rows first, in their order; any catalog field without a row (a type
	// never set up, or a field added later) follows with its defaults.
	private static List<FastInfoFieldSetting> Merge(IEnumerable<OrganizationTypeInfoField> rows)
	{
		var settings = new List<FastInfoFieldSetting>();
		foreach (var row in rows.OrderBy(r => r.SortOrder))
		{
			if (FastInfoFields.Find(row.FieldKey) is not { } def)
				continue;
			settings.Add(new(def.Key, def.DefaultLabel, def.Help, def.CardAllowed, row.Label,
				row.ShowOnProfile, def.CardAllowed && row.ShowOnCard));
		}
		foreach (var def in FastInfoFields.All.Where(d => settings.All(s => s.Key != d.Key)))
			settings.Add(new(def.Key, def.DefaultLabel, def.Help, def.CardAllowed, null, def.DefaultOnProfile, def.DefaultOnCard));
		return settings;
	}

	public async Task<OrgOpResult> SaveSettingsAsync(int organizationTypeId, IReadOnlyList<FastInfoFieldSetting> ordered, CancellationToken cancellationToken = default)
	{
		if (ordered.Any(s => FastInfoFields.Find(s.Key) is null))
			return new(false, "Unknown field.");
		if (ordered.Select(s => s.Key).Distinct().Count() != ordered.Count)
			return new(false, "Each field can appear only once.");
		if (ordered.Any(s => (s.Label?.Trim().Length ?? 0) > MaxLabelLength))
			return new(false, $"Labels can be at most {MaxLabelLength} characters.");

		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		if (!await db.OrganizationTypes.AnyAsync(t => t.Id == organizationTypeId, cancellationToken))
			return new(false, "That Organization Type no longer exists.");

		var existing = await db.OrganizationTypeInfoFields
			.Where(f => f.OrganizationTypeId == organizationTypeId)
			.ToDictionaryAsync(f => f.FieldKey, cancellationToken);

		for (var i = 0; i < ordered.Count; i++)
		{
			var s = ordered[i];
			if (!existing.TryGetValue(s.Key, out var row))
			{
				row = new OrganizationTypeInfoField { OrganizationTypeId = organizationTypeId, FieldKey = s.Key };
				db.OrganizationTypeInfoFields.Add(row);
			}
			var label = s.Label?.Trim();
			row.Label = string.IsNullOrEmpty(label) || label == s.DefaultLabel ? null : label;
			row.ShowOnProfile = s.ShowOnProfile;
			row.ShowOnCard = s.CardAllowed && s.ShowOnCard;
			row.SortOrder = i;
		}

		await db.SaveChangesAsync(cancellationToken);
		return new(true, null);
	}

	// ---- A community's own general information ------------------------------

	public async Task<GeneralInfo?> GetGeneralInfoAsync(Guid organizationId, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		return await db.Organizations
			.Where(o => o.Id == organizationId)
			.Select(o => new GeneralInfo(o.Address, o.Phone, o.ContactEmail, o.MeetingInfo, o.JoinUrl))
			.FirstOrDefaultAsync(cancellationToken);
	}

	public static string? Validate(GeneralInfo info)
	{
		if ((info.Address?.Trim().Length ?? 0) > 500) return "Address can be at most 500 characters.";
		if ((info.MeetingInfo?.Trim().Length ?? 0) > 500) return "Meetings can be at most 500 characters.";
		if ((info.Phone?.Trim().Length ?? 0) > 50) return "Phone can be at most 50 characters.";
		if (!string.IsNullOrWhiteSpace(info.ContactEmail))
		{
			var email = info.ContactEmail.Trim();
			if (email.Length > 256 || !MailAddress.TryCreate(email, out var parsed) || parsed.Address != email)
				return "Enter a valid email address, like info@example.org.";
		}
		if (!string.IsNullOrWhiteSpace(info.JoinUrl))
		{
			var url = info.JoinUrl.Trim();
			if (url.Length > 512 || WebUrl(url) is null)
				return "The join or donate link must be a full web address starting with https://.";
		}
		return null;
	}

	public async Task<OrgOpResult> SaveGeneralInfoAsync(Guid organizationId, GeneralInfo info, CancellationToken cancellationToken = default)
	{
		if (Validate(info) is { } error)
			return new(false, error);

		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		var org = await db.Organizations.FirstOrDefaultAsync(o => o.Id == organizationId, cancellationToken);
		if (org is null)
			return new(false, "That Organization no longer exists.");

		org.Address = Clean(info.Address);
		org.Phone = Clean(info.Phone);
		org.ContactEmail = Clean(info.ContactEmail);
		org.MeetingInfo = Clean(info.MeetingInfo);
		org.JoinUrl = Clean(info.JoinUrl);
		org.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(cancellationToken);
		return new(true, null);
	}

	private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

	// ---- A community's links (CLAUDE.md §0a: any platform, no fixed columns) ----

	public const int MaxLinks = 20;

	public async Task<List<CommunityLinkEdit>> GetLinksAsync(Guid organizationId, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		return await db.OrganizationLinks
			.Where(l => l.OrganizationId == organizationId)
			.OrderBy(l => l.SortOrder)
			.Select(l => new CommunityLinkEdit(l.Label, l.Url, l.Kind))
			.ToListAsync(cancellationToken);
	}

	// The footer links for a hosted site: its Organization's links.
	public async Task<List<CommunityLink>> GetLinksForSiteAsync(Guid siteId, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		var rows = await db.OrganizationLinks
			.Where(l => l.Organization.SiteId == siteId)
			.OrderBy(l => l.SortOrder)
			.Select(l => new { l.Label, l.Url })
			.ToListAsync(cancellationToken);
		return rows.Where(l => WebUrl(l.Url) is not null).Select(l => new CommunityLink(l.Label, WebUrl(l.Url)!)).ToList();
	}

	// The group's own description (Organization.Description), for a site's
	// welcome; null when it has none.
	public async Task<string?> GetDescriptionForSiteAsync(Guid siteId, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		var description = await db.Organizations.Where(o => o.SiteId == siteId).Select(o => o.Description).FirstOrDefaultAsync(cancellationToken);
		return string.IsNullOrWhiteSpace(description) ? null : description.Trim();
	}

	public async Task<Guid?> GetOrganizationIdForSiteAsync(Guid siteId, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		return await db.Organizations.Where(o => o.SiteId == siteId).Select(o => (Guid?)o.Id).FirstOrDefaultAsync(cancellationToken);
	}

	public static string? ValidateLinks(IReadOnlyList<CommunityLinkEdit> links)
	{
		if (links.Count > MaxLinks)
			return $"A community can have at most {MaxLinks} links.";
		foreach (var link in links)
		{
			if (string.IsNullOrWhiteSpace(link.Label))
				return "Every link needs a name, like \"Facebook\" or \"Volunteer sign-ups\".";
			if (link.Label.Trim().Length > 100)
				return "Link names can be at most 100 characters.";
			if (link.Url is null || link.Url.Trim().Length > 512 || WebUrl(link.Url) is null)
				return $"The link \"{link.Label.Trim()}\" must be a full web address starting with https://.";
		}
		return null;
	}

	// Replaces the whole list, in the given order.
	public async Task<OrgOpResult> SaveLinksAsync(Guid organizationId, IReadOnlyList<CommunityLinkEdit> links, CancellationToken cancellationToken = default)
	{
		if (ValidateLinks(links) is { } error)
			return new(false, error);

		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		if (!await db.Organizations.AnyAsync(o => o.Id == organizationId, cancellationToken))
			return new(false, "That Organization no longer exists.");

		db.OrganizationLinks.RemoveRange(db.OrganizationLinks.Where(l => l.OrganizationId == organizationId));
		for (var i = 0; i < links.Count; i++)
		{
			db.OrganizationLinks.Add(new OrganizationLink
			{
				OrganizationId = organizationId,
				Label = links[i].Label.Trim(),
				Url = links[i].Url.Trim(),
				Kind = links[i].Kind,
				SortOrder = i,
			});
		}
		await db.SaveChangesAsync(cancellationToken);
		return new(true, null);
	}

	// ---- Public page --------------------------------------------------------

	public async Task<FastInfoView> GetProfileAsync(
		OrganizationSummary org, string? hostedUrl, string? parentHref, DateTimeOffset now, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		var data = await LoadAsync(db, [org], now, cancellationToken);
		var settings = data.Settings[org.OrganizationTypeId];

		var items = new List<FastInfoItem>();
		var links = new List<CommunityLink>();
		var linksLabel = settings.First(s => s.Key == FastInfoFields.Links).EffectiveLabel;

		foreach (var s in settings.Where(s => s.ShowOnProfile))
		{
			if (s.Key == FastInfoFields.Links)
			{
				if (data.Links.TryGetValue(org.Id, out var orgLinks))
					links.AddRange(orgLinks);
				continue;
			}
			items.AddRange(Build(s, org, data, hostedUrl, parentHref));
		}

		return new FastInfoView(items, linksLabel, links);
	}

	// ---- Directory cards ----------------------------------------------------

	public async Task<Dictionary<Guid, List<FastInfoItem>>> GetCardItemsAsync(
		IReadOnlyCollection<OrganizationSummary> orgs, DateTimeOffset now, CancellationToken cancellationToken = default)
	{
		if (orgs.Count == 0)
			return new();

		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		var data = await LoadAsync(db, orgs, now, cancellationToken);

		return orgs.ToDictionary(o => o.Id, o => data.Settings[o.OrganizationTypeId]
			.Where(s => s.ShowOnCard && s.CardAllowed)
			.SelectMany(s => Build(s, o, data, hostedUrl: null, parentHref: null))
			.ToList());
	}

	// ---- Shared -------------------------------------------------------------

	private sealed record TypeInfo(IdentifierRequirement Requirement, string? IdentifierLabel);
	private sealed record LevelInfo(string? IdentifierLabel);
	private sealed record Loaded(
		Dictionary<int, List<FastInfoFieldSetting>> Settings,
		Dictionary<int, TypeInfo> Types,
		Dictionary<Guid, LevelInfo> Levels,
		Dictionary<int, (string Label, string TypeName)> CurrentCycles,
		Dictionary<Guid, GeneralInfo> General,
		Dictionary<Guid, List<CommunityLink>> Links);

	private static async Task<Loaded> LoadAsync(AppDbContext db, IReadOnlyCollection<OrganizationSummary> orgs, DateTimeOffset now, CancellationToken ct)
	{
		var typeIds = orgs.Select(o => o.OrganizationTypeId).Distinct().ToList();
		var orgIds = orgs.Select(o => o.Id).ToList();
		var siteIds = orgs.Where(o => o.SiteId != null).Select(o => o.SiteId!.Value).Distinct().ToList();

		var rows = await db.OrganizationTypeInfoFields.Where(f => typeIds.Contains(f.OrganizationTypeId)).ToListAsync(ct);
		var settings = typeIds.ToDictionary(id => id, id => Merge(rows.Where(r => r.OrganizationTypeId == id)));

		var types = await db.OrganizationTypes
			.Where(t => typeIds.Contains(t.Id))
			.ToDictionaryAsync(t => t.Id, t => new TypeInfo(t.IdentifierRequirement, t.IdentifierLabel), ct);

		var levelIds = orgs.Select(o => o.OrganizationLevelId).Distinct().ToList();
		var levels = await db.OrganizationLevels
			.Where(l => levelIds.Contains(l.Id))
			.ToDictionaryAsync(l => l.Id, l => new LevelInfo(l.IdentifierLabel), ct);

		// SQLite (tests) can't compare DateTimeOffset in SQL, so filter in memory;
		// there are only a handful of cycles per type.
		var cycles = (await db.OperationalCycles.Where(c => typeIds.Contains(c.OrganizationTypeId)).ToListAsync(ct))
			.Where(c => c.StartDate <= now && now <= c.EndDate)
			.GroupBy(c => c.OrganizationTypeId)
			.ToDictionary(g => g.Key, g => g.OrderByDescending(c => c.StartDate).Select(c => (c.DisplayLabel, c.CycleTypeName)).First());

		var general = await db.Organizations
			.Where(o => orgIds.Contains(o.Id))
			.Select(o => new { o.Id, Info = new GeneralInfo(o.Address, o.Phone, o.ContactEmail, o.MeetingInfo, o.JoinUrl) })
			.ToDictionaryAsync(x => x.Id, x => x.Info, ct);

		var linkRows = await db.OrganizationLinks
			.Where(l => orgIds.Contains(l.OrganizationId))
			.OrderBy(l => l.SortOrder)
			.Select(l => new { l.OrganizationId, l.Label, l.Url })
			.ToListAsync(ct);
		var links = linkRows
			.Where(l => WebUrl(l.Url) is not null)
			.GroupBy(l => l.OrganizationId)
			.ToDictionary(g => g.Key, g => g.Select(l => new CommunityLink(l.Label, WebUrl(l.Url)!)).ToList());

		return new Loaded(settings, types, levels, cycles, general, links);
	}

	private static IEnumerable<FastInfoItem> Build(FastInfoFieldSetting s, OrganizationSummary org, Loaded data, string? hostedUrl, string? parentHref)
	{
		var info = data.General.GetValueOrDefault(org.Id) ?? new GeneralInfo(null, null, null, null, null);
		var label = s.EffectiveLabel;

		switch (s.Key)
		{
			case FastInfoFields.Website:
				var external = WebUrl(org.ExternalUrl);
				if (WebUrl(hostedUrl) is { } hosted)
				{
					yield return new(s.Key, label, DisplayUrl(hosted), hosted, IsButton: true);
					if (external is not null)
						yield return new(s.Key, $"Other {label.ToLowerInvariant()}", DisplayUrl(external), external, IsButton: true);
				}
				else if (external is not null)
					yield return new(s.Key, label, DisplayUrl(external), external, IsButton: true);
				break;

			case FastInfoFields.Address when !string.IsNullOrWhiteSpace(info.Address):
				yield return new(s.Key, label, info.Address.Trim(),
					"https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString(info.Address.Trim()));
				break;

			case FastInfoFields.Meetings when !string.IsNullOrWhiteSpace(info.MeetingInfo):
				yield return new(s.Key, label, info.MeetingInfo.Trim());
				break;

			case FastInfoFields.Join when WebUrl(info.JoinUrl) is { } join:
				yield return new(s.Key, label, DisplayUrl(join), join, IsButton: true);
				break;

			case FastInfoFields.Email when !string.IsNullOrWhiteSpace(info.ContactEmail):
				yield return new(s.Key, label, info.ContactEmail.Trim(), "mailto:" + info.ContactEmail.Trim());
				break;

			case FastInfoFields.Phone when !string.IsNullOrWhiteSpace(info.Phone):
				var digits = new string(info.Phone.Where(c => char.IsDigit(c) || c == '+').ToArray());
				yield return new(s.Key, label, info.Phone.Trim(), digits.Length >= 7 ? "tel:" + digits : null);
				break;

			case FastInfoFields.PartOf when org.ParentOrganizationName is not null:
				yield return new(s.Key, label, org.ParentOrganizationName, parentHref);
				break;

			case FastInfoFields.Level:
				yield return new(s.Key, label, org.OrganizationLevelName);
				break;

			case FastInfoFields.Identifier when !string.IsNullOrWhiteSpace(org.IdentifierValue)
					&& data.Types.TryGetValue(org.OrganizationTypeId, out var type)
					&& type.Requirement != IdentifierRequirement.NotUsed:
				// Renamed in Fast info > the level's own ID label > the type's.
				var idLabel = !string.IsNullOrWhiteSpace(s.Label) ? s.Label.Trim()
					: TerminologyService.IdentifierLabel(data.Levels.GetValueOrDefault(org.OrganizationLevelId)?.IdentifierLabel, type.IdentifierLabel);
				yield return new(s.Key, idLabel, org.IdentifierValue);
				break;

			case FastInfoFields.CurrentCycle when data.CurrentCycles.TryGetValue(org.OrganizationTypeId, out var cycle):
				var cycleLabel = !string.IsNullOrWhiteSpace(s.Label) ? s.Label.Trim()
					: !string.IsNullOrWhiteSpace(cycle.TypeName) ? cycle.TypeName : s.DefaultLabel;
				yield return new(s.Key, cycleLabel, cycle.Label);
				break;
		}
	}

	// Only http(s) addresses become links; anything else is ignored.
	public static string? WebUrl(string? url) =>
		Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
			? uri.ToString()
			: null;

	// "https://www.example.org/pta/" -> "example.org/pta"
	public static string DisplayUrl(string url)
	{
		if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
			return url;
		var host = uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host[4..] : uri.Host;
		return (host + uri.AbsolutePath).TrimEnd('/');
	}
}
