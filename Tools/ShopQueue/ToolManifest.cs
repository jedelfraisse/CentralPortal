using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShopQueue.Data;
using ShopQueue.Services;
using SiteEngine.Enums;
using SiteEngine.Tools;

namespace ShopQueue;

// Shop Queue: cars in and out of an auto repair shop during the day
// (md/SpecialToolsTasks.md). Customers check in on their own phone, the
// counter approves and schedules each car, and a TV shows every car's status.
public sealed class ShopQueueManifest : IToolManifest
{
	public const string Name = "ShopQueue";

	public static class Keys
	{
		// Check a car in and see your own cars. Any signed-in person: a
		// customer has no role in the shop's Organization.
		public const string CheckIn = "ShopQueue.CheckIn";

		// Run the day: approve and schedule check-ins, move cars through the
		// bays. Counter staff and mechanics.
		public const string Work = "ShopQueue.Work";

		// The service list, and filling or clearing made-up cars.
		public const string Manage = "ShopQueue.Manage";
	}

	public string ToolName => Name;
	public string DisplayName => "Shop Queue";
	public string Version => "0.1.0";
	public ToolScope Scope => ToolScope.Organization;
	public string Category => "Business";
	public string? IconClass => "fa-solid fa-car";
	public string? AdminHref => "/shop/counter";

	public IReadOnlyList<ToolVisitorAction> VisitorActions { get; } =
	[
		new("Check in", "/shop/checkin", "fa-solid fa-car", Primary: true),
		new("Your car's status", "/shop/my-cars", "fa-solid fa-clock"),
	];

	public IReadOnlyList<ToolPermissionKey> Permissions { get; } =
	[
		new(Keys.CheckIn, "Check a car in and see your own cars", SiteRole.Viewer),
		new(Keys.Work, "Approve, schedule and move cars through the day", SiteRole.Officer),
		new(Keys.Manage, "Edit the service list and the made-up cars", SiteRole.SiteAdmin),
	];

	public void RegisterServices(IServiceCollection services)
	{
		services.AddSingleton<IDbContextFactory<ShopQueueDbContext>, ShopQueueDbContextFactory>();
		services.AddSingleton<IToolDatabase, ShopQueueDatabase>();
		services.AddScoped<ShopQueueService>();
	}
}
