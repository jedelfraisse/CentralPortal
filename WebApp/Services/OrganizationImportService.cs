using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Entities;
using SiteEngine.Enums;

namespace WebApp.Services;

public record ImportOptions(
	int OrganizationTypeId, Guid OrganizationLevelId, Guid? ParentOrganizationId,
	string? DefaultState, OrganizationVisibility Visibility,
	// A school PTA's join page (MemberHub, GiveBacks…) is often its only web
	// presence, so by default it doubles as the website when there isn't one.
	bool JoinLinkAsWebsite = true);

public record ImportRow(
	int Line, string? Identifier, string Name, string? Address,
	string? JoinUrl, string? Phone, string? Email, string? Website);

public enum ImportAction { Create, Update, Unchanged, Error }

public record ImportPlanRow(ImportRow Row, ImportAction Action, Guid? ExistingId, string? ExistingName, string? Note);

public record ImportPlan(IReadOnlyList<ImportPlanRow> Rows, string? Error)
{
	public int Count(ImportAction action) => Rows.Count(r => r.Action == action);
}

public record ImportResult(int Created, int Updated, int Unchanged, int Errors, string? Error);

// Bulk-adds communities from a pasted table: tab-separated (copied straight
// from a web page or spreadsheet) or CSV, with a header row. Built for lists
// like PTA's "Find a PTA" results (PTA ID, PTA, Address, City, ZIP Code,
// Join URL), but any source with a name column works.
//
// Safe to run again: rows match existing communities of the same type by ID,
// or (for ones without an ID yet) by name, and an update only fills fields
// that are still blank, never overwriting what an admin has edited. Names
// are never changed by an import.
public partial class OrganizationImportService(IDbContextFactory<AppDbContext> dbFactory)
{
	private readonly IDbContextFactory<AppDbContext> _dbFactory = dbFactory;

	public const int MaxRows = 1000;

	// Header names we recognise for each field (compared lowercased, without
	// punctuation or spaces).
	private static readonly Dictionary<string, string[]> Headers = new()
	{
		["id"] = ["ptaid", "id", "identifier", "number", "unitnumber", "troopnumber", "orgid", "organizationid"],
		["name"] = ["pta", "name", "organization", "organizationname", "ptaname", "community", "group"],
		["address"] = ["address", "street", "streetaddress", "address1"],
		["city"] = ["city", "town"],
		["state"] = ["state", "st", "province"],
		["zip"] = ["zipcode", "zip", "postalcode", "postcode"],
		["join"] = ["joinurl", "join", "joinlink", "donateurl"],
		["phone"] = ["phone", "telephone", "phonenumber"],
		["email"] = ["email", "contactemail", "emailaddress"],
		["website"] = ["website", "url", "web", "site"],
	};

	// ---- Parsing ---------------------------------------------------------------

	public static (List<ImportRow> Rows, string? Error) Parse(string? text, string? defaultState)
	{
		var lines = (text ?? string.Empty)
			.Replace("\r\n", "\n").Replace('\r', '\n')
			.Split('\n')
			.Select((l, i) => (Text: l, Line: i + 1))
			.Where(l => !string.IsNullOrWhiteSpace(l.Text))
			.ToList();
		if (lines.Count == 0)
			return ([], "Paste a table with a header row first.");

		var delimiter = lines[0].Text.Contains('\t') ? '\t' : ',';
		var header = SplitLine(lines[0].Text, delimiter).Select(Key).ToList();
		int Col(string field) => header.FindIndex(h => Headers[field].Contains(h));

		var nameCol = Col("name");
		if (nameCol < 0)
			return ([], "The first line must be a header row with a name column, e.g. \"PTA ID, PTA, Address, City, ZIP Code\".");
		int idCol = Col("id"), addressCol = Col("address"), cityCol = Col("city"), stateCol = Col("state"),
			zipCol = Col("zip"), joinCol = Col("join"), phoneCol = Col("phone"), emailCol = Col("email"), websiteCol = Col("website");

		if (lines.Count - 1 > MaxRows)
			return ([], $"That's more than {MaxRows} rows. Import it in smaller batches.");

		var rows = new List<ImportRow>();
		foreach (var (lineText, line) in lines.Skip(1))
		{
			var cells = SplitLine(lineText, delimiter);
			string? Cell(int col) => col >= 0 && col < cells.Count && !string.IsNullOrWhiteSpace(cells[col]) ? cells[col].Trim() : null;

			// A repeated header (pasting several result pages) is skipped.
			if (Key(Cell(nameCol) ?? "") == header[nameCol])
				continue;

			var state = Cell(stateCol) ?? (string.IsNullOrWhiteSpace(defaultState) ? null : defaultState.Trim());
			rows.Add(new ImportRow(
				line,
				Cell(idCol),
				Cell(nameCol) ?? string.Empty,
				ComposeAddress(Cell(addressCol), Cell(cityCol), state, Cell(zipCol)),
				Cell(joinCol), Cell(phoneCol), Cell(emailCol), Cell(websiteCol)));
		}
		return (rows, rows.Count == 0 ? "There are no rows under the header." : null);
	}

	// "1441 Stephens Rd, Virginia Beach, VA 23454-1528"
	public static string? ComposeAddress(string? street, string? city, string? state, string? zip)
	{
		var stateZip = string.Join(' ', new[] { state, zip }.Where(p => !string.IsNullOrWhiteSpace(p)));
		var parts = new[] { street, city, stateZip }.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
		return parts.Count == 0 ? null : string.Join(", ", parts);
	}

	private static string Key(string header) => NonAlphanumeric().Replace(header.ToLowerInvariant(), "");

	// Splits one line; for CSV, honours "quoted, values" and "" escapes.
	private static List<string> SplitLine(string line, char delimiter)
	{
		if (delimiter == '\t')
			return line.Split('\t').ToList();

		var cells = new List<string>();
		var cell = new StringBuilder();
		var quoted = false;
		for (var i = 0; i < line.Length; i++)
		{
			var c = line[i];
			if (quoted)
			{
				if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { cell.Append('"'); i++; }
				else if (c == '"') quoted = false;
				else cell.Append(c);
			}
			else if (c == '"') quoted = true;
			else if (c == ',') { cells.Add(cell.ToString()); cell.Clear(); }
			else cell.Append(c);
		}
		cells.Add(cell.ToString());
		return cells;
	}

	// "Bayside Middle School PTA" and "Bayside Middle" both become "bayside middle",
	// so a community added by hand (or from a site) is recognised by name.
	public static string NameKey(string name)
	{
		var words = NonAlphanumericSpace().Replace(name.ToLowerInvariant(), " ")
			.Split(' ', StringSplitOptions.RemoveEmptyEntries)
			.Where(w => !IgnoredNameWords.Contains(w));
		return string.Join(' ', words);
	}

	private static readonly HashSet<string> IgnoredNameWords =
		["pta", "ptsa", "pto", "parent", "teacher", "student", "association", "organization", "school", "the", "of", "and"];

	[GeneratedRegex("[^a-z0-9]")]
	private static partial Regex NonAlphanumeric();

	[GeneratedRegex("[^a-z0-9 ]")]
	private static partial Regex NonAlphanumericSpace();

	private static bool IsWebUrl(string? value) =>
		Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

	private static bool IsEmail(string? value) =>
		!string.IsNullOrWhiteSpace(value) && value.Contains('@') && !value.Contains(' ') && value.IndexOf('@') > 0 && value.LastIndexOf('.') > value.IndexOf('@');

	// ---- Planning --------------------------------------------------------------

	public async Task<ImportPlan> PlanAsync(string? text, ImportOptions options, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		var (plan, _) = await BuildPlanAsync(db, text, options, cancellationToken);
		return plan;
	}

	private async Task<(ImportPlan Plan, Dictionary<Guid, Organization> Existing)> BuildPlanAsync(
		AppDbContext db, string? text, ImportOptions options, CancellationToken cancellationToken)
	{
		var empty = new Dictionary<Guid, Organization>();
		var type = await db.OrganizationTypes.FirstOrDefaultAsync(t => t.Id == options.OrganizationTypeId, cancellationToken);
		if (type is null)
			return (new ImportPlan([], "Choose an Organization Type."), empty);
		var level = await db.OrganizationLevels.FirstOrDefaultAsync(
			l => l.Id == options.OrganizationLevelId && l.OrganizationTypeId == type.Id, cancellationToken);
		if (level is null)
			return (new ImportPlan([], "Choose a Level of that type."), empty);
		if (options.ParentOrganizationId is { } parentId)
		{
			var parent = await db.Organizations.Include(o => o.OrganizationLevel)
				.FirstOrDefaultAsync(o => o.Id == parentId, cancellationToken);
			if (parent is null || parent.OrganizationTypeId != type.Id)
				return (new ImportPlan([], "The parent must be a community of the same type."), empty);
			if (parent.OrganizationLevel.Rank >= level.Rank)
				return (new ImportPlan([], $"\"{parent.Name}\" isn't above {level.Name} in the hierarchy."), empty);
		}

		var (rows, parseError) = Parse(text, options.DefaultState);
		if (parseError is not null)
			return (new ImportPlan([], parseError), empty);

		var idLabel = type.IdentifierLabel ?? "ID";
		var usesIds = type.IdentifierRequirement != IdentifierRequirement.NotUsed;
		if (!usesIds && rows.Any(r => r.Identifier is not null))
			return (new ImportPlan([], $"{type.Name} doesn't use IDs yet. Turn on \"Organization ID\" on its Description tab first, so imports can match rows to communities by {idLabel}."), empty);

		var existing = await db.Organizations.Where(o => o.OrganizationTypeId == type.Id).ToListAsync(cancellationToken);
		var byId = existing.Where(o => o.IdentifierValue is not null)
			.GroupBy(o => o.IdentifierValue!, StringComparer.OrdinalIgnoreCase)
			.ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
		var byName = existing.Where(o => o.IdentifierValue is null)
			.GroupBy(o => NameKey(o.Name))
			.Where(g => g.Key.Length > 0 && g.Count() == 1)
			.ToDictionary(g => g.Key, g => g.First());

		var planned = new List<ImportPlanRow>();
		var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		var seenNames = new HashSet<string>();
		foreach (var row in rows)
		{
			string? Problem()
			{
				if (string.IsNullOrWhiteSpace(row.Name)) return "No name.";
				if (row.Name.Length > 256) return "Name is longer than 256 characters.";
				if (row.Identifier?.Length > 64) return $"{idLabel} is longer than 64 characters.";
				if (row.Address?.Length > 500) return "Address is longer than 500 characters.";
				if (row.Phone?.Length > 50) return "Phone is longer than 50 characters.";
				if (row.Email?.Length > 256 || row.JoinUrl?.Length > 512 || row.Website?.Length > 512) return "A link or email is too long.";
				if (type.IdentifierRequirement == IdentifierRequirement.Required && row.Identifier is null) return $"No {idLabel}.";
				if (row.Identifier is not null && !seenIds.Add(row.Identifier)) return $"{idLabel} {row.Identifier} appears twice in this list.";
				if (row.Identifier is null && !seenNames.Add(NameKey(row.Name))) return "This name appears twice in this list.";
				return null;
			}
			if (Problem() is { } problem)
			{
				planned.Add(new(row, ImportAction.Error, null, null, problem));
				continue;
			}

			var notes = new List<string>();
			var clean = row with
			{
				JoinUrl = Keep(row.JoinUrl, IsWebUrl, "Join link isn't a full web address (https://…); skipped.", notes),
				Website = Keep(row.Website, IsWebUrl, "Website isn't a full web address (https://…); skipped.", notes),
				Email = Keep(row.Email, IsEmail, "Email doesn't look like an email address; skipped.", notes),
			};
			if (options.JoinLinkAsWebsite && clean.Website is null && clean.JoinUrl is not null)
				clean = clean with { Website = clean.JoinUrl };

			var match = row.Identifier is not null && byId.TryGetValue(row.Identifier, out var m) ? m
				: byName.TryGetValue(NameKey(row.Name), out var n) ? n
				: null;

			if (match is null)
			{
				planned.Add(new(clean, ImportAction.Create, null, null, notes.Count == 0 ? null : string.Join(" ", notes)));
				continue;
			}

			// Retired groups aren't touched by imports; bringing one back is a
			// deliberate step on its own page.
			if (match.RetiredAtUtc is not null)
			{
				planned.Add(new(clean, ImportAction.Error, match.Id, match.Name, OrganizationService.RetiredMatchMessage(match)));
				continue;
			}

			if (match.IdentifierValue is null && row.Identifier is not null)
				notes.Insert(0, $"Matched by name; its {idLabel} will be set.");
			var changes = Changes(match, clean, options);
			planned.Add(new(clean, changes.Count == 0 ? ImportAction.Unchanged : ImportAction.Update, match.Id, match.Name,
				changes.Count == 0 ? (notes.Count == 0 ? null : string.Join(" ", notes))
				: string.Join(" ", notes.Prepend("Fills in: " + string.Join(", ", changes) + "."))));
		}

		return (new ImportPlan(planned, null), existing.ToDictionary(o => o.Id));
	}

	private static string? Keep(string? value, Func<string?, bool> valid, string note, List<string> notes)
	{
		if (value is null || valid(value))
			return value;
		notes.Add(note);
		return null;
	}

	// What an import would fill in on an existing community: blanks only.
	private static List<string> Changes(Organization org, ImportRow row, ImportOptions options)
	{
		var changes = new List<string>();
		if (org.IdentifierValue is null && row.Identifier is not null) changes.Add("ID");
		if (org.Address is null && row.Address is not null) changes.Add("address");
		if (org.Phone is null && row.Phone is not null) changes.Add("phone");
		if (org.ContactEmail is null && row.Email is not null) changes.Add("email");
		if (org.JoinUrl is null && row.JoinUrl is not null) changes.Add("join link");
		if (org.ExternalUrl is null && org.SiteId is null && row.Website is not null) changes.Add("website");
		if (org.ParentOrganizationId is null && options.ParentOrganizationId is not null && org.Id != options.ParentOrganizationId) changes.Add("parent");
		return changes;
	}

	// ---- Applying --------------------------------------------------------------

	// Re-plans against the current data (so a stale preview can't do harm), then
	// creates and fills in exactly what that plan says.
	public async Task<ImportResult> ApplyAsync(string? text, ImportOptions options, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		var (plan, existing) = await BuildPlanAsync(db, text, options, cancellationToken);
		if (plan.Error is not null)
			return new ImportResult(0, 0, 0, 0, plan.Error);

		var now = DateTimeOffset.UtcNow;
		foreach (var item in plan.Rows)
		{
			var row = item.Row;
			if (item.Action == ImportAction.Create)
			{
				db.Organizations.Add(new Organization
				{
					Name = row.Name.Trim(),
					OrganizationTypeId = options.OrganizationTypeId,
					OrganizationLevelId = options.OrganizationLevelId,
					ParentOrganizationId = options.ParentOrganizationId,
					IdentifierValue = row.Identifier,
					Visibility = options.Visibility,
					Address = row.Address,
					Phone = row.Phone,
					ContactEmail = row.Email,
					JoinUrl = row.JoinUrl,
					ExternalUrl = row.Website,
				});
			}
			else if (item.Action == ImportAction.Update && item.ExistingId is { } id && existing.TryGetValue(id, out var org))
			{
				org.IdentifierValue ??= row.Identifier;
				org.Address ??= row.Address;
				org.Phone ??= row.Phone;
				org.ContactEmail ??= row.Email;
				org.JoinUrl ??= row.JoinUrl;
				if (org.SiteId is null)
					org.ExternalUrl ??= row.Website;
				if (org.ParentOrganizationId is null && org.Id != options.ParentOrganizationId)
					org.ParentOrganizationId = options.ParentOrganizationId;
				org.UpdatedAtUtc = now;
			}
		}

		try
		{
			await db.SaveChangesAsync(cancellationToken);
		}
		catch (DbUpdateException)
		{
			return new ImportResult(0, 0, 0, 0, "Nothing was imported: the database rejected the changes. Preview again and check for duplicate IDs.");
		}

		return new ImportResult(plan.Count(ImportAction.Create), plan.Count(ImportAction.Update),
			plan.Count(ImportAction.Unchanged), plan.Count(ImportAction.Error), null);
	}
}
