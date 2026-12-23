using Microsoft.EntityFrameworkCore;
using ShopQueue.Data;
using ShopQueue.Models;

namespace ShopQueue.Services;

// What a customer (or the counter, for them) fills in to check a car in.
public sealed class CheckInRequest
{
	public string? UserId { get; set; }
	public string? Email { get; set; }

	public string CustomerName { get; set; } = string.Empty;
	public string Phone { get; set; } = string.Empty;

	// A car they've brought before, or a new one by plate.
	public Guid? VehicleId { get; set; }
	public string? Plate { get; set; }
	public int? Year { get; set; }
	public string? Make { get; set; }
	public string? Model { get; set; }
	public string? Vin { get; set; }

	public List<Guid> ServiceIds { get; set; } = [];
	public bool Waiting { get; set; }
	public string? Notes { get; set; }
}

public sealed record CheckInResult(CheckIn? CheckIn, string? Error)
{
	public static CheckInResult Fail(string error) => new(null, error);
}

// Everything Shop Queue stores, for one shop at a time. Every call takes the
// OrganizationId the page got from IToolAccess, so one shop can never read or
// change another's.
public class ShopQueueService(IDbContextFactory<ShopQueueDbContext> dbFactory)
{
	// ---- Service list ----

	public async Task<List<ShopService>> ListServicesAsync(Guid organizationId, bool includeInactive = false, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		return await db.Services.AsNoTracking()
			.Where(s => s.OrganizationId == organizationId && (includeInactive || s.Active))
			.OrderBy(s => s.SortOrder).ThenBy(s => s.Name)
			.ToListAsync(ct);
	}

	// Adds (Id not in the database yet) or updates a service. Returns an
	// error message, or null when saved.
	public async Task<string?> SaveServiceAsync(Guid organizationId, ShopService input, CancellationToken ct = default)
	{
		if (string.IsNullOrWhiteSpace(input.Name))
			return "Give the service a name.";
		if (input.PriceLow < 0 || input.PriceHigh < 0)
			return "Prices can't be negative.";
		if (input.PriceLow is { } low && input.PriceHigh is { } high && high < low)
			return "The high price is below the low price.";
		if (input.Minutes is <= 0)
			return "The time must be more than 0 minutes.";

		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var row = await db.Services.FirstOrDefaultAsync(s => s.Id == input.Id, ct);
		if (row is not null && row.OrganizationId != organizationId)
			return "That service belongs to another shop.";

		if (row is null)
		{
			var last = await db.Services.Where(s => s.OrganizationId == organizationId)
				.Select(s => (int?)s.SortOrder).MaxAsync(ct) ?? 0;
			row = new ShopService { Id = input.Id, OrganizationId = organizationId, SortOrder = last + 1, IsDemo = input.IsDemo };
			db.Services.Add(row);
		}

		row.Name = input.Name.Trim();
		row.PriceLow = input.PriceLow;
		row.PriceHigh = input.PriceHigh;
		row.Minutes = input.Minutes;
		row.Active = input.Active;
		await db.SaveChangesAsync(ct);
		return null;
	}

	// ---- Customers' cars ----

	public async Task<List<Vehicle>> MyVehiclesAsync(Guid organizationId, string userId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		// A customer has a few cars: sorted here, oldest first.
		var cars = await db.Vehicles.AsNoTracking()
			.Where(v => v.OrganizationId == organizationId && v.OwnerUserId == userId)
			.ToListAsync(ct);
		return cars.OrderBy(v => v.CreatedAtUtc).ToList();
	}

	// A customer's check-ins, newest first (today's open ones are what their
	// page leads with).
	public async Task<List<CheckIn>> MyCheckInsAsync(Guid organizationId, string userId, int take = 20, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		return await db.CheckIns.AsNoTracking()
			.Include(c => c.Vehicle).Include(c => c.Services)
			.Where(c => c.OrganizationId == organizationId && c.CustomerUserId == userId)
			.OrderByDescending(c => c.Day).ThenByDescending(c => c.Number)
			.Take(take)
			.ToListAsync(ct);
	}

	// ---- Check-in ----

	public static string NormalizePlate(string? plate) =>
		new string((plate ?? string.Empty).Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

	// Upper case, letters and digits only. A VIN never uses I, O or Q.
	public static string? NormalizeVin(string? vin)
	{
		var clean = NormalizePlate(vin);
		return clean.Length == 0 ? null : clean;
	}

	public static bool IsValidVin(string vin) =>
		vin.Length == 17 && !vin.Any(c => c is 'I' or 'O' or 'Q');

	public async Task<CheckInResult> CheckInAsync(Guid organizationId, CheckInRequest request, DateOnly day, CancellationToken ct = default)
	{
		if (string.IsNullOrWhiteSpace(request.CustomerName))
			return CheckInResult.Fail("Enter your name.");
		if (request.Phone.Count(char.IsDigit) < 7)
			return CheckInResult.Fail("Enter a phone number the shop can call.");
		if (request.ServiceIds.Count == 0 && string.IsNullOrWhiteSpace(request.Notes))
			return CheckInResult.Fail("Pick at least one service, or say what you need in the notes.");

		await using var db = await dbFactory.CreateDbContextAsync(ct);

		Vehicle? vehicle;
		if (request.VehicleId is { } vehicleId)
		{
			vehicle = await db.Vehicles.FirstOrDefaultAsync(v => v.Id == vehicleId && v.OrganizationId == organizationId, ct);
			// A customer can only pick their own car.
			if (vehicle is null || (request.UserId is not null && vehicle.OwnerUserId != request.UserId))
				return CheckInResult.Fail("That car isn't one of yours. Enter its license plate instead.");
		}
		else
		{
			var plate = NormalizePlate(request.Plate);
			if (plate.Length < 2 || plate.Length > 12)
				return CheckInResult.Fail("Enter the car's license plate.");
			var vin = NormalizeVin(request.Vin);
			if (vin is not null && !IsValidVin(vin))
				return CheckInResult.Fail("A VIN has 17 letters and numbers (never I, O or Q). Leave it blank if you're not sure.");

			// The same customer's car, found by VIN first (a plate can move to
			// another car), then by plate unless that car has a different VIN.
			vehicle = null;
			if (request.UserId is not null)
			{
				var mine = await db.Vehicles.Where(v => v.OrganizationId == organizationId && v.OwnerUserId == request.UserId).ToListAsync(ct);
				vehicle = (vin is null ? null : mine.FirstOrDefault(v => v.Vin == vin))
					?? mine.FirstOrDefault(v => v.Plate == plate && (vin is null || v.Vin is null || v.Vin == vin));
			}
			if (vehicle is not null)
				vehicle.Plate = plate;
			if (vehicle is null)
			{
				vehicle = new Vehicle
				{
					OrganizationId = organizationId,
					OwnerUserId = request.UserId,
					OwnerEmail = Clean(request.Email)?.ToLowerInvariant(),
					Plate = plate,
				};
				db.Vehicles.Add(vehicle);
			}
			vehicle.Vin = vin ?? vehicle.Vin;
			vehicle.Year = request.Year ?? vehicle.Year;
			vehicle.Make = Clean(request.Make) ?? vehicle.Make;
			vehicle.Model = Clean(request.Model) ?? vehicle.Model;
		}

		var alreadyIn = await db.CheckIns.AnyAsync(c => c.OrganizationId == organizationId && c.Day == day
			&& c.VehicleId == vehicle.Id
			&& c.Status != CheckInStatus.PickedUp && c.Status != CheckInStatus.Cancelled, ct);
		if (alreadyIn)
			return CheckInResult.Fail("That car is already checked in today.");

		var picked = request.ServiceIds.Count == 0 ? [] : await db.Services
			.Where(s => s.OrganizationId == organizationId && s.Active && request.ServiceIds.Contains(s.Id))
			.OrderBy(s => s.SortOrder)
			.ToListAsync(ct);

		var number = (await db.CheckIns.Where(c => c.OrganizationId == organizationId && c.Day == day)
			.Select(c => (int?)c.Number).MaxAsync(ct) ?? 0) + 1;

		var checkIn = new CheckIn
		{
			OrganizationId = organizationId,
			Vehicle = vehicle,
			Day = day,
			Number = number,
			CustomerUserId = request.UserId,
			CustomerName = request.CustomerName.Trim(),
			Phone = request.Phone.Trim(),
			Email = Clean(request.Email)?.ToLowerInvariant(),
			Waiting = request.Waiting,
			Notes = Clean(request.Notes),
			Services = picked.Select(s => new CheckInService
			{
				ServiceId = s.Id, Name = s.Name, PriceLow = s.PriceLow, PriceHigh = s.PriceHigh, Minutes = s.Minutes,
			}).ToList(),
		};
		db.CheckIns.Add(checkIn);
		await db.SaveChangesAsync(ct);
		return new CheckInResult(checkIn, null);
	}

	// ---- The day ----

	// Every check-in for the day: the counter's list and the board's source.
	// Arrived ones first in the order they came; then the line-up in order;
	// finished ones last.
	public async Task<List<CheckIn>> DayAsync(Guid organizationId, DateOnly day, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var rows = await db.CheckIns.AsNoTracking()
			.Include(c => c.Vehicle).Include(c => c.Services)
			.Where(c => c.OrganizationId == organizationId && c.Day == day)
			.ToListAsync(ct);
		return rows
			.OrderBy(c => c.Status switch { CheckInStatus.Arrived => 0, CheckInStatus.PickedUp or CheckInStatus.Cancelled => 2, _ => 1 })
			.ThenBy(c => c.Status == CheckInStatus.Arrived ? c.Number : c.QueuePosition ?? int.MaxValue)
			.ThenBy(c => c.Number)
			.ToList();
	}

	// What the counter is offered when it schedules a car: the time the car
	// before it should finish (or now, rounded up to the next quarter hour),
	// and the picked services' typical minutes added up.
	public static (TimeOnly Start, int? Minutes) Suggest(CheckIn checkIn, IEnumerable<CheckIn> day, TimeOnly now)
	{
		var minutes = checkIn.Services.Sum(s => s.Minutes ?? 0);
		var lastFinish = day
			.Where(c => c.Id != checkIn.Id && c.IsOpen && c.Status != CheckInStatus.Arrived)
			.Select(c => c.EstimatedFinish)
			.Where(t => t is not null)
			.Max();
		var roundedNow = RoundUpToQuarter(now);
		var start = lastFinish is { } finish && finish > roundedNow ? finish : roundedNow;
		return (start, minutes > 0 ? minutes : null);
	}

	private static TimeOnly RoundUpToQuarter(TimeOnly time)
	{
		var minutes = time.Hour * 60 + time.Minute + (time.Second > 0 || time.Millisecond > 0 ? 1 : 0);
		var rounded = (minutes + 14) / 15 * 15;
		// Past 23:45 it would wrap to tomorrow; keep it on the same day.
		return rounded >= 24 * 60 ? new TimeOnly(23, 45) : new TimeOnly(rounded / 60, rounded % 60);
	}

	// Approves an arrived car: it joins the end of the line-up with its
	// estimated start and length. Scheduling again just changes the times.
	public async Task<string?> ScheduleAsync(Guid organizationId, Guid checkInId, TimeOnly start, int? minutes, CancellationToken ct = default)
	{
		if (minutes is <= 0)
			return "The time must be more than 0 minutes.";
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var row = await db.CheckIns.FirstOrDefaultAsync(c => c.Id == checkInId && c.OrganizationId == organizationId, ct);
		if (row is null)
			return "That check-in wasn't found.";
		if (!row.IsOpen)
			return "That car has already gone.";

		if (row.QueuePosition is null)
		{
			row.QueuePosition = (await db.CheckIns
				.Where(c => c.OrganizationId == organizationId && c.Day == row.Day && c.QueuePosition != null)
				.Select(c => c.QueuePosition).MaxAsync(ct) ?? 0) + 1;
		}
		if (row.Status == CheckInStatus.Arrived)
			row.Status = CheckInStatus.Scheduled;
		row.EstimatedStart = start;
		row.EstimatedMinutes = minutes;
		row.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(ct);
		return null;
	}

	// Swaps a car with the one before (up) or after it in the line-up.
	public async Task MoveAsync(Guid organizationId, Guid checkInId, bool up, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var row = await db.CheckIns.FirstOrDefaultAsync(c => c.Id == checkInId && c.OrganizationId == organizationId, ct);
		if (row?.QueuePosition is not { } position)
			return;
		var line = db.CheckIns.Where(c => c.OrganizationId == organizationId && c.Day == row.Day && c.QueuePosition != null && c.Id != row.Id);
		var other = up
			? await line.Where(c => c.QueuePosition < position).OrderByDescending(c => c.QueuePosition).FirstOrDefaultAsync(ct)
			: await line.Where(c => c.QueuePosition > position).OrderBy(c => c.QueuePosition).FirstOrDefaultAsync(ct);
		if (other is null)
			return;
		(row.QueuePosition, other.QueuePosition) = (other.QueuePosition, row.QueuePosition);
		row.UpdatedAtUtc = other.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(ct);
	}

	public async Task<string?> SetStatusAsync(Guid organizationId, Guid checkInId, CheckInStatus status, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var row = await db.CheckIns.FirstOrDefaultAsync(c => c.Id == checkInId && c.OrganizationId == organizationId, ct);
		if (row is null)
			return "That check-in wasn't found.";
		if (status == CheckInStatus.Arrived && row.QueuePosition is not null)
			return "A scheduled car can't go back to just checked in.";
		if (row.Status == CheckInStatus.Arrived && status is not (CheckInStatus.Cancelled or CheckInStatus.Arrived))
			return "Schedule the car first.";
		row.Status = status;
		row.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(ct);
		return null;
	}

	// ---- The lobby board ----

	// What the TV shows for a car: a first name and the plate's last 3
	// characters. Never a full name or a phone number.
	public static string BoardName(CheckIn checkIn)
	{
		var first = checkIn.CustomerName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
		var plate = checkIn.Vehicle?.Plate ?? "";
		var tail = plate.Length <= 3 ? plate : plate[^3..];
		return string.IsNullOrEmpty(tail) ? first : $"{first} · …{tail}";
	}

	// ---- Made-up data for a preview shop ----

	public async Task<bool> HasDemoDataAsync(Guid organizationId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		return await db.CheckIns.AnyAsync(c => c.OrganizationId == organizationId && c.IsDemo, ct)
			|| await db.Services.AnyAsync(s => s.OrganizationId == organizationId && s.IsDemo, ct);
	}

	// Fills the day with made-up cars at every stage, and a starter service
	// list if the shop has none yet. Rows are marked IsDemo.
	public async Task FillDemoAsync(Guid organizationId, DateOnly day, TimeOnly now, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);

		var services = await db.Services.Where(s => s.OrganizationId == organizationId && s.Active).OrderBy(s => s.SortOrder).ToListAsync(ct);
		if (services.Count == 0)
		{
			var order = 0;
			services = DemoData.Services.Select(s => new ShopService
			{
				OrganizationId = organizationId, Name = s.Name, PriceLow = s.Low, PriceHigh = s.High, Minutes = s.Minutes,
				SortOrder = ++order, IsDemo = true,
			}).ToList();
			db.Services.AddRange(services);
		}

		var number = await db.CheckIns.Where(c => c.OrganizationId == organizationId && c.Day == day)
			.Select(c => (int?)c.Number).MaxAsync(ct) ?? 0;
		var position = await db.CheckIns.Where(c => c.OrganizationId == organizationId && c.Day == day)
			.Select(c => c.QueuePosition).MaxAsync(ct) ?? 0;

		var start = new TimeOnly(Math.Clamp(now.Hour - 2, 7, 15), 0);
		foreach (var car in DemoData.Cars)
		{
			var vehicle = new Vehicle
			{
				OrganizationId = organizationId, Plate = car.Plate, Year = car.Year, Make = car.Make, Model = car.Model, IsDemo = true,
			};
			var picked = car.Services.Select(i => services[i % services.Count]).ToList();
			var minutes = picked.Sum(s => s.Minutes ?? 30);
			var checkIn = new CheckIn
			{
				OrganizationId = organizationId, Vehicle = vehicle, Day = day, Number = ++number,
				CustomerName = car.Name, Phone = "(757) 555-01" + number.ToString("00"), Waiting = car.Waiting,
				Status = car.Status, IsDemo = true,
				Services = picked.Select(s => new CheckInService
				{
					ServiceId = s.Id, Name = s.Name, PriceLow = s.PriceLow, PriceHigh = s.PriceHigh, Minutes = s.Minutes,
				}).ToList(),
			};
			if (car.Status != CheckInStatus.Arrived)
			{
				checkIn.QueuePosition = ++position;
				checkIn.EstimatedStart = start;
				checkIn.EstimatedMinutes = minutes;
				start = start.AddMinutes(minutes);
			}
			db.CheckIns.Add(checkIn);
		}
		await db.SaveChangesAsync(ct);
	}

	// Removes every made-up row (cars, check-ins, starter services) and
	// nothing real. Used before a preview shop goes live.
	public async Task ClearDemoAsync(Guid organizationId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		db.CheckIns.RemoveRange(await db.CheckIns.Where(c => c.OrganizationId == organizationId && c.IsDemo).ToListAsync(ct));
		await db.SaveChangesAsync(ct);
		db.Vehicles.RemoveRange(await db.Vehicles.Where(v => v.OrganizationId == organizationId && v.IsDemo).ToListAsync(ct));
		db.Services.RemoveRange(await db.Services.Where(s => s.OrganizationId == organizationId && s.IsDemo).ToListAsync(ct));
		await db.SaveChangesAsync(ct);
	}

	private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

// The shop's own clock. Eastern time for now, like the PTA sites' SchoolClock
// (WebApp): a per-Organization time zone replaces both when a shop outside
// Eastern time arrives.
public static class ShopClock
{
	private static readonly TimeZoneInfo Zone = ResolveZone();

	public static DateTime Now() => TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Zone).DateTime;
	public static DateOnly Today() => DateOnly.FromDateTime(Now());
	public static TimeOnly TimeNow() => TimeOnly.FromDateTime(Now());
	public static DateTime ToShopTime(DateTimeOffset utc) => TimeZoneInfo.ConvertTime(utc, Zone).DateTime;

	private static TimeZoneInfo ResolveZone()
	{
		foreach (var id in new[] { "America/New_York", "Eastern Standard Time" })
		{
			try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
			catch (TimeZoneNotFoundException) { }
			catch (InvalidTimeZoneException) { }
		}
		return TimeZoneInfo.Utc;
	}
}

// Made-up names, cars and services for preview shops. 555 phone numbers and
// plates that don't follow any state's pattern.
public static class DemoData
{
	public sealed record DemoService(string Name, decimal? Low, decimal? High, int? Minutes);
	public sealed record DemoCar(string Name, string Plate, int Year, string Make, string Model, bool Waiting, CheckInStatus Status, int[] Services);

	public static IReadOnlyList<DemoService> Services { get; } =
	[
		new("Oil change", 40, 70, 30),
		new("State inspection", 20, 20, 30),
		new("Tire rotation", 25, 40, 30),
		new("Brake check", 0, 0, 20),
		new("Front brake pads", 150, 250, 90),
		new("Battery test and replace", 120, 220, 30),
		new("Check engine light diagnosis", 90, 120, 60),
	];

	public static IReadOnlyList<DemoCar> Cars { get; } =
	[
		new("Maria Lopez", "DEMO101", 2018, "Honda", "Civic", true, CheckInStatus.Ready, [0]),
		new("James Carter", "DEMO202", 2015, "Ford", "F-150", false, CheckInStatus.InBay, [1, 0]),
		new("Priya Shah", "DEMO303", 2020, "Toyota", "RAV4", false, CheckInStatus.WaitingOnParts, [4]),
		new("Tom Becker", "DEMO404", 2012, "Chevrolet", "Malibu", true, CheckInStatus.Scheduled, [1]),
		new("Alicia Grant", "DEMO505", 2017, "Nissan", "Altima", false, CheckInStatus.Scheduled, [0, 2]),
		new("Kevin Nguyen", "DEMO606", 2019, "Subaru", "Outback", true, CheckInStatus.Arrived, [1]),
		new("Rosa Diaz", "DEMO707", 2014, "Jeep", "Wrangler", false, CheckInStatus.Arrived, [6]),
	];
}
