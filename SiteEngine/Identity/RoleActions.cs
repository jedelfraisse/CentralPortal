namespace SiteEngine.Identity;

// A role's actions are tools' permission keys ("EventHub.Manage"), stored as
// one comma-separated string. This is the only place that reads or writes it.
public static class RoleActions
{
	public static SortedSet<string> Parse(string? actions) =>
		new((actions ?? string.Empty)
			.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
			StringComparer.Ordinal);

	public static string Format(IEnumerable<string> actions) =>
		string.Join(",", new SortedSet<string>(
			actions.Select(a => a.Trim()).Where(a => a.Length > 0), StringComparer.Ordinal));
}
