using Microsoft.Extensions.DependencyInjection;
using SiteEngine.Enums;

namespace SiteEngine.Tools;

// A tool's whole registration: every tool project ships exactly one class
// implementing this (md/ToolsArchitecture.md §2). The ToolRegistry finds it
// at startup; WebApp never names a tool in code.
//
// Routes aren't listed here: a tool's pages are ordinary Razor components
// with @page, found because the tool's assembly is given to the Router.
public interface IToolManifest
{
	// Stable identity: folder, project, assembly, OrganizationTools.ToolName
	// and /tools/<toolname> all use it. Never rename.
	string ToolName { get; }

	string DisplayName { get; }
	string Version { get; }
	ToolScope Scope { get; }

	// Grouping on /portal-tools, e.g. "Events".
	string Category { get; }

	// Font Awesome class, e.g. "fa-solid fa-calendar-days".
	string? IconClass { get; }

	// The permission keys this tool checks, each with the lowest role that
	// has it until per-group permission grants are built (§6).
	IReadOnlyList<ToolPermissionKey> Permissions { get; }

	// Other tools that must be on for this one to work (Bingo needs
	// EventHub). Turning this tool on needs them on first.
	IReadOnlyList<string> Requires => [];

	// For now most tools are offered only to groups whose website we host.
	bool RequiresHostedSite => true;

	// Where a group's admins start using the tool on their own site,
	// e.g. "/events/manage". Null when there's nothing to manage.
	string? AdminHref => null;

	// A tool that can be added to an event (EventHub's "the event is the hub").
	// {eventId} is replaced with the event's id, e.g. "/events/manage/{eventId}/bingo".
	string? EventLinkTemplate => null;

	// Buttons for visitors to the group's site, e.g. Shop Queue's "Check in".
	// A Storefront site shows them in its header and on its home page when
	// the tool is on.
	IReadOnlyList<ToolVisitorAction> VisitorActions => [];

	// Part of Central Portal itself (the Website): on for every group with a
	// hosted site, never turned on or off, its pages in WebApp.
	bool IsCore => false;

	// The tool's own services. Called once at startup.
	void RegisterServices(IServiceCollection services);
}

// A button a tool offers visitors: "Check in" → /shop/checkin. Primary: the
// one main button (a Storefront header shows only the first primary one).
public sealed record ToolVisitorAction(string Label, string Href, string? IconClass = null, bool Primary = false);

// One permission a tool checks, e.g. "EventHub.Manage". MinimumRole is who
// has it by default: a group's admins (SiteAdmin), officers, or members.
public sealed record ToolPermissionKey(string Key, string Description, SiteRole MinimumRole);

public enum ToolScope
{
	// Used on a group's own site, turned on per Organization.
	Organization = 0,

	// Used on the Portal itself.
	Portal = 1,
}

// Put on WebApp's assembly by its build, once per tool it references
// (ProjectReference with Tool="true"), so the registry knows which assemblies
// to load without scanning every DLL.
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class ToolAssemblyAttribute(string assemblyName) : Attribute
{
	public string AssemblyName { get; } = assemblyName;
}
