using SiteEngine.Enums;

namespace SiteEngine.Tools;

// How a tool's page asks "may this person do this here?". WebApp implements
// it from the current site, its Organization, the person's role and the
// OrganizationTools row, so a tool never needs WebApp.
public interface IToolAccess
{
	Task<ToolAccessResult> ForCurrentSiteAsync(string toolName, CancellationToken cancellationToken = default);
}

public sealed record ToolAccessResult(
	Guid? OrganizationId,
	string? OrganizationName,
	bool Enabled,
	bool SignedIn,
	SiteRole Role,
	IReadOnlySet<string> Permissions)
{
	public static ToolAccessResult None { get; } =
		new(null, null, false, false, SiteRole.Viewer, new HashSet<string>());

	// True only when the tool is on for this group and the person holds the key.
	public bool Has(string permissionKey) => Enabled && Permissions.Contains(permissionKey);

	// The keys a person holds: every key whose minimum role they meet.
	// Anonymous visitors hold none.
	public static IReadOnlySet<string> PermissionsFor(IToolManifest manifest, bool signedIn, SiteRole role) =>
		signedIn
			? manifest.Permissions.Where(p => role >= p.MinimumRole).Select(p => p.Key).ToHashSet(StringComparer.Ordinal)
			: new HashSet<string>();
}
