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
		public const string EditMenu = "Website.EditMenu";
		public const string EditPages = "Website.EditPages";
		public const string EditHomeBoxes = "Website.EditHomeBoxes";
		public const string EditSchedule = "Website.EditSchedule";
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
		new(Keys.PostContent, "Post the newsletter, deadlines and calendar dates on the website", SiteRole.Officer),
		new(Keys.EditHomeBoxes, "Change the boxes on the website's home page", SiteRole.Officer),
		new(Keys.EditSchedule, "Keep the Calendar's schedule: which days are A or B days (or game days), and which are off", SiteRole.Officer),
		new(Keys.EditPages, "Add and change every page of the website (a section's \"Roles that can edit\" roles can edit just its pages)", SiteRole.SiteAdmin),
		new(Keys.EditMenu, "Change the website's menu: add, rename, hide and order its sections", SiteRole.SiteAdmin),
	];

	public void RegisterServices(IServiceCollection services) { }
}
