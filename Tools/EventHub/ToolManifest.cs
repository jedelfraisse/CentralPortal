using EventHub.Data;
using EventHub.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SiteEngine.Enums;
using SiteEngine.Tools;

namespace EventHub;

public sealed class EventHubManifest : IToolManifest
{
	public const string Name = "EventHub";

	public static class Keys
	{
		// See events that aren't published yet.
		public const string View = "EventHub.View";

		// Create and edit events, add tools to them.
		public const string Manage = "EventHub.Manage";
	}

	public string ToolName => Name;
	public string DisplayName => "EventHub";
	public string Version => "0.1.0";
	public ToolScope Scope => ToolScope.Organization;
	public string Category => "Events";
	public string? IconClass => "fa-solid fa-calendar-days";
	public string? AdminHref => "/events/manage";

	public IReadOnlyList<ToolPermissionKey> Permissions { get; } =
	[
		new(Keys.View, "See draft events", SiteRole.Officer),
		new(Keys.Manage, "Create and edit events, and add tools to them", SiteRole.SiteAdmin),
	];

	public void RegisterServices(IServiceCollection services)
	{
		services.AddSingleton<IDbContextFactory<EventHubDbContext>, EventHubDbContextFactory>();
		services.AddSingleton<IToolDatabase, EventHubDatabase>();
		services.AddScoped<EventService>();
	}
}
