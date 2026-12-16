using Microsoft.Extensions.DependencyInjection;
using SiteEngine.Enums;

namespace SiteEngine.Tools;

// The Website: part of Central Portal itself, not a tool project (IsCore).
// It's on for every group whose website we host, can't be turned off, and
// declares the website's actions like any tool, so roles can carry them
// (md/Roles.md). Its pages are in WebApp (/admin/content).
public sealed class WebsiteManifest : IToolManifest
{
	public const string Name = "Website";

	public static class Keys
	{
		public const string PostContent = "Website.PostContent";
		public const string EditPages = "Website.EditPages";
	}

	public string ToolName => Name;
	public string DisplayName => "Website";
	public string Version => "1.0.0";
	public ToolScope Scope => ToolScope.Organization;
	public string Category => "Websites";
	public string? IconClass => "fa-solid fa-globe";
	public bool IsCore => true;
	public string? AdminHref => "/admin/content";

	public IReadOnlyList<ToolPermissionKey> Permissions { get; } =
	[
		new(Keys.PostContent, "Post news, events, deadlines and Good to Know on the website", SiteRole.Officer),
		new(Keys.EditPages, "Change the website's menu and its pages", SiteRole.SiteAdmin),
	];

	public void RegisterServices(IServiceCollection services) { }
}
