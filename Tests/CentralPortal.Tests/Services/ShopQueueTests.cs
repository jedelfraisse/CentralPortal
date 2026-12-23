using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ShopQueue;
using ShopQueue.Data;
using ShopQueue.Models;
using ShopQueue.Services;
using SiteEngine.Enums;
using SiteEngine.Tools;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

// Shop Queue (md/SpecialToolsTasks.md): customers check in on their phone,
// the counter approves and schedules each car, the board shows what's safe
// to show, and made-up cars clear without touching real ones.
public sealed class ShopQueueTests : IDisposable
{
	private static readonly DateOnly Day = new(2027, 3, 8);

	private readonly SqliteConnection _connection = new("DataSource=:memory:");
	private readonly ShopQueueService _shop;
	private readonly Guid _org = Guid.NewGuid();
	private readonly Guid _otherShop = Guid.NewGuid();

	public ShopQueueTests()
	{
		_connection.Open();
		var options = new DbContextOptionsBuilder<ShopQueueDbContext>().UseSqlite(_connection).Options;
		using (var db = new ShopQueueDbContext(options))
			db.Database.EnsureCreated();
		_shop = new ShopQueueService(new Factory(options));
	}

	public void Dispose() => _connection.Dispose();

	private sealed class Factory(DbContextOptions<ShopQueueDbContext> options) : IDbContextFactory<ShopQueueDbContext>
	{
		public ShopQueueDbContext CreateDbContext() => new(options);
	}

	private async Task<ShopService> AddServiceAsync(string name, decimal? low, decimal? high, int? minutes)
	{
		var service = new ShopService { Name = name, PriceLow = low, PriceHigh = high, Minutes = minutes };
		Assert.Null(await _shop.SaveServiceAsync(_org, service));
		return service;
	}

	private static CheckInRequest Request(string userId, string plate, params Guid[] services) => new()
	{
		UserId = userId, Email = $"{userId}@example.com", CustomerName = "Maria Lopez", Phone = "(757) 555-0123",
		Plate = plate, Year = 2018, Make = "Honda", Model = "Civic", ServiceIds = [.. services],
	};

	[Fact]
	public void The_web_app_build_lists_Shop_Queue()
	{
		var registry = ToolRegistry.FromHostAssembly(typeof(ToolAccess).Assembly);
		var tool = Assert.Single(registry.Tools, t => t.Name == ShopQueueManifest.Name);
		Assert.Equal("shopqueue", tool.PageSlug);
	}

	[Fact]
	public void A_signed_in_customer_can_check_in_but_only_staff_run_the_day()
	{
		var manifest = new ShopQueueManifest();

		var customer = ToolAccessResult.PermissionsFor(manifest, signedIn: true, SiteRole.Viewer);
		Assert.Contains(ShopQueueManifest.Keys.CheckIn, customer);
		Assert.DoesNotContain(ShopQueueManifest.Keys.Work, customer);

		var mechanic = ToolAccessResult.PermissionsFor(manifest, signedIn: true, SiteRole.Officer);
		Assert.Contains(ShopQueueManifest.Keys.Work, mechanic);
		Assert.DoesNotContain(ShopQueueManifest.Keys.Manage, mechanic);

		Assert.Contains(ShopQueueManifest.Keys.Manage, ToolAccessResult.PermissionsFor(manifest, signedIn: true, SiteRole.SiteAdmin));
		Assert.Empty(ToolAccessResult.PermissionsFor(manifest, signedIn: false, SiteRole.Viewer));
	}

	[Fact]
	public async Task Services_show_price_ranges_and_are_checked()
	{
		await AddServiceAsync("Oil change", 40, 70, 30);
		Assert.Equal("The high price is below the low price.",
			await _shop.SaveServiceAsync(_org, new ShopService { Name = "Brakes", PriceLow = 200, PriceHigh = 100 }));

		var service = Assert.Single(await _shop.ListServicesAsync(_org));
		Assert.Equal("$40–$70", Money.Range(service.PriceLow, service.PriceHigh));
		Assert.Equal("$20", Money.Range(20, 20));
		Assert.Equal("from $90", Money.Range(90, null));
		Assert.Null(Money.Range(null, null));

		// Another shop sees none of it.
		Assert.Empty(await _shop.ListServicesAsync(_otherShop));
	}

	[Fact]
	public async Task A_customer_checks_in_before_opening_and_their_car_is_remembered()
	{
		var oil = await AddServiceAsync("Oil change", 40, 70, 30);

		var first = await _shop.CheckInAsync(_org, Request("u1", "abc 1234", oil.Id), Day);
		Assert.Null(first.Error);
		Assert.Equal(1, first.CheckIn!.Number);
		Assert.Equal(CheckInStatus.Arrived, first.CheckIn.Status);
		Assert.Equal("ABC1234", first.CheckIn.Vehicle.Plate);

		// The picked service is copied with its price range.
		var line = Assert.Single(first.CheckIn.Services);
		Assert.Equal(("Oil change", 40m, 70m), (line.Name, line.PriceLow!.Value, line.PriceHigh!.Value));

		// Their car is listed for next time, and the same car can't be checked in twice in a day.
		var car = Assert.Single(await _shop.MyVehiclesAsync(_org, "u1"));
		Assert.Equal("That car is already checked in today.",
			(await _shop.CheckInAsync(_org, new CheckInRequest { UserId = "u1", CustomerName = "Maria", Phone = "7575550123", VehicleId = car.Id, ServiceIds = [oil.Id] }, Day)).Error);

		// The next day they just pick it.
		var nextDay = await _shop.CheckInAsync(_org, new CheckInRequest { UserId = "u1", CustomerName = "Maria", Phone = "7575550123", VehicleId = car.Id, ServiceIds = [oil.Id] }, Day.AddDays(1));
		Assert.Null(nextDay.Error);
		Assert.Single(await _shop.MyVehiclesAsync(_org, "u1"));

		// Someone else can't check in a car that isn't theirs.
		Assert.NotNull((await _shop.CheckInAsync(_org, new CheckInRequest { UserId = "u2", CustomerName = "X", Phone = "7575550199", VehicleId = car.Id, ServiceIds = [oil.Id] }, Day.AddDays(2))).Error);
	}

	[Fact]
	public async Task A_VIN_is_optional_and_keeps_a_car_right_when_its_plate_moves()
	{
		var oil = await AddServiceAsync("Oil change", 40, 70, 30);

		// Optional: no VIN is fine; a wrong-looking one is refused.
		Assert.Null((await _shop.CheckInAsync(_org, Request("u1", "OLD111", oil.Id), Day)).Error);
		var bad = Request("u1", "XYZ999", oil.Id);
		bad.Vin = "123";
		Assert.StartsWith("A VIN has 17", (await _shop.CheckInAsync(_org, bad, Day)).Error);

		// The customer's car gets its VIN on a later visit (spaces and case don't matter).
		var withVin = Request("u1", "OLD111", oil.Id);
		withVin.Vin = "1hgcm82633a004352";
		Assert.Null((await _shop.CheckInAsync(_org, withVin, Day.AddDays(1))).Error);
		var car = Assert.Single(await _shop.MyVehiclesAsync(_org, "u1"));
		Assert.Equal("1HGCM82633A004352", car.Vin);

		// New plates on the same car: the VIN finds it, and the plate is updated.
		var newPlate = Request("u1", "NEW222", oil.Id);
		newPlate.Vin = "1HGCM82633A004352";
		Assert.Null((await _shop.CheckInAsync(_org, newPlate, Day.AddDays(2))).Error);
		car = Assert.Single(await _shop.MyVehiclesAsync(_org, "u1"));
		Assert.Equal("NEW222", car.Plate);

		// The old plate on a different car (different VIN) is a different car.
		var otherCar = Request("u1", "NEW222", oil.Id);
		otherCar.Vin = "2T1BURHE0JC012345";
		Assert.Null((await _shop.CheckInAsync(_org, otherCar, Day.AddDays(3))).Error);
		Assert.Equal(2, (await _shop.MyVehiclesAsync(_org, "u1")).Count);
	}

	[Fact]
	public async Task Check_in_needs_a_name_a_phone_a_plate_and_something_to_do()
	{
		Assert.Equal("Enter your name.", (await _shop.CheckInAsync(_org, new CheckInRequest { Phone = "7575550123", Plate = "AB1", Notes = "x" }, Day)).Error);
		Assert.Equal("Enter a phone number the shop can call.", (await _shop.CheckInAsync(_org, new CheckInRequest { CustomerName = "A", Phone = "55", Plate = "AB1", Notes = "x" }, Day)).Error);
		Assert.Equal("Enter the car's license plate.", (await _shop.CheckInAsync(_org, new CheckInRequest { CustomerName = "A", Phone = "7575550123", Notes = "x" }, Day)).Error);
		Assert.StartsWith("Pick at least one service", (await _shop.CheckInAsync(_org, new CheckInRequest { CustomerName = "A", Phone = "7575550123", Plate = "AB1" }, Day)).Error);

		// Notes alone are enough ("noise when braking").
		Assert.Null((await _shop.CheckInAsync(_org, new CheckInRequest { CustomerName = "A", Phone = "7575550123", Plate = "AB1", Notes = "Noise when braking" }, Day)).Error);
	}

	[Fact]
	public async Task The_counter_schedules_cars_one_after_another_and_can_reorder_them()
	{
		var oil = await AddServiceAsync("Oil change", 40, 70, 30);
		var inspection = await AddServiceAsync("State inspection", 20, 20, 30);
		var a = (await _shop.CheckInAsync(_org, Request("u1", "AAA111", oil.Id, inspection.Id), Day)).CheckIn!;
		var b = (await _shop.CheckInAsync(_org, Request("u2", "BBB222", oil.Id), Day)).CheckIn!;

		// Arrived cars wait at the top in the order they came.
		var day = await _shop.DayAsync(_org, Day);
		Assert.Equal([a.Id, b.Id], day.Select(c => c.Id));

		// The first suggestion: now, rounded up to the quarter hour, for the services' minutes.
		var (start, minutes) = ShopQueueService.Suggest(day[0], day, new TimeOnly(7, 2));
		Assert.Equal((new TimeOnly(7, 15), 60), (start, minutes!.Value));
		Assert.Null(await _shop.ScheduleAsync(_org, a.Id, start, minutes));

		// The next car is offered the time the first should finish.
		day = await _shop.DayAsync(_org, Day);
		var second = day.Single(c => c.Id == b.Id);
		Assert.Equal(new TimeOnly(8, 15), ShopQueueService.Suggest(second, day, new TimeOnly(7, 5)).Start);
		Assert.Null(await _shop.ScheduleAsync(_org, b.Id, new TimeOnly(8, 15), 30));

		day = await _shop.DayAsync(_org, Day);
		Assert.All(day, c => Assert.Equal(CheckInStatus.Scheduled, c.Status));
		Assert.Equal([a.Id, b.Id], day.Select(c => c.Id));

		await _shop.MoveAsync(_org, b.Id, up: true);
		Assert.Equal([b.Id, a.Id], (await _shop.DayAsync(_org, Day)).Select(c => c.Id));

		// Another shop can't touch it.
		Assert.Equal("That check-in wasn't found.", await _shop.SetStatusAsync(_otherShop, a.Id, CheckInStatus.Ready));
	}

	[Fact]
	public async Task A_car_moves_through_the_bay_and_off_the_board()
	{
		var oil = await AddServiceAsync("Oil change", 40, 70, 30);
		var car = (await _shop.CheckInAsync(_org, Request("u1", "AAA111", oil.Id), Day)).CheckIn!;

		Assert.Equal("Schedule the car first.", await _shop.SetStatusAsync(_org, car.Id, CheckInStatus.InBay));
		Assert.Null(await _shop.ScheduleAsync(_org, car.Id, new TimeOnly(7, 0), 30));
		Assert.Null(await _shop.SetStatusAsync(_org, car.Id, CheckInStatus.InBay));
		Assert.Null(await _shop.SetStatusAsync(_org, car.Id, CheckInStatus.Ready));

		var mine = Assert.Single(await _shop.MyCheckInsAsync(_org, "u1"));
		Assert.Equal(CheckInStatus.Ready, mine.Status);

		Assert.Null(await _shop.SetStatusAsync(_org, car.Id, CheckInStatus.PickedUp));
		Assert.False((await _shop.DayAsync(_org, Day)).Single().IsOpen);
	}

	[Fact]
	public void The_board_shows_a_first_name_and_the_plates_last_three_only()
	{
		var checkIn = new CheckIn { CustomerName = "Maria Elena Lopez", Phone = "(757) 555-0123", Vehicle = new Vehicle { Plate = "ABC1234" } };
		var shown = ShopQueueService.BoardName(checkIn);
		Assert.Equal("Maria · …234", shown);
		Assert.DoesNotContain("Lopez", shown);
		Assert.DoesNotContain("555", shown);
	}

	[Fact]
	public async Task Made_up_cars_fill_a_preview_and_clear_without_touching_real_ones()
	{
		var oil = await AddServiceAsync("Oil change", 40, 70, 30);
		var real = (await _shop.CheckInAsync(_org, Request("u1", "REAL01", oil.Id), Day)).CheckIn!;

		await _shop.FillDemoAsync(_org, Day, new TimeOnly(9, 0));
		var day = await _shop.DayAsync(_org, Day);
		Assert.Equal(DemoData.Cars.Count + 1, day.Count);
		Assert.Contains(day, c => c.Status == CheckInStatus.Ready);
		Assert.Contains(day, c => c.Status == CheckInStatus.Arrived && c.IsDemo);
		Assert.True(await _shop.HasDemoDataAsync(_org));
		// The shop already had a service list, so no starter list was added.
		Assert.Single(await _shop.ListServicesAsync(_org));

		await _shop.ClearDemoAsync(_org);
		var left = Assert.Single(await _shop.DayAsync(_org, Day));
		Assert.Equal(real.Id, left.Id);
		Assert.False(await _shop.HasDemoDataAsync(_org));
	}

	[Fact]
	public async Task A_shop_with_no_services_gets_a_made_up_starter_list_that_clears_too()
	{
		await _shop.FillDemoAsync(_org, Day, new TimeOnly(9, 0));
		Assert.Equal(DemoData.Services.Count, (await _shop.ListServicesAsync(_org)).Count);

		await _shop.ClearDemoAsync(_org);
		Assert.Empty(await _shop.ListServicesAsync(_org));
		Assert.Empty(await _shop.DayAsync(_org, Day));
	}
}
