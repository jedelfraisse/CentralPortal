namespace ShopQueue.Models;

// Links to Organizations and accounts are plain ids: they live in
// AppDbContext, a different context (SiteEngine/Tools/ToolDatabase.cs).
// IsDemo marks made-up rows, so a preview shop can be cleared before it
// goes live without touching anything real.

// One line of the shop's service list: "Oil change, $40–$70, about 30 min".
// Customers pick from it at check-in.
public class ShopService
{
	public Guid Id { get; set; } = Guid.NewGuid();
	public Guid OrganizationId { get; set; }

	public string Name { get; set; } = string.Empty;
	public decimal? PriceLow { get; set; }
	public decimal? PriceHigh { get; set; }

	// A typical time, used to suggest how long a car will take.
	public int? Minutes { get; set; }

	public int SortOrder { get; set; }

	// Off: no longer offered at check-in; past check-ins keep their copy.
	public bool Active { get; set; } = true;

	public bool IsDemo { get; set; }
}

// A customer's car. Owned by the account that checked it in, so a returning
// customer picks it instead of typing it again.
public class Vehicle
{
	public Guid Id { get; set; } = Guid.NewGuid();
	public Guid OrganizationId { get; set; }

	// The Identity user id of the customer (null for a car entered at the
	// counter for someone without an account), and the email they used.
	public string? OwnerUserId { get; set; }
	public string? OwnerEmail { get; set; }

	// Upper case, no spaces: "ABC1234".
	public string Plate { get; set; } = string.Empty;
	public int? Year { get; set; }
	public string? Make { get; set; }
	public string? Model { get; set; }

	// Optional, 17 characters. It stays with the car when a plate moves to
	// another car, so a known VIN wins over the plate when matching.
	public string? Vin { get; set; }

	public bool IsDemo { get; set; }
	public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

	public string Describe() =>
		string.Join(' ', new[] { Year?.ToString(), Make, Model }.Where(s => !string.IsNullOrWhiteSpace(s))) is { Length: > 0 } car
			? $"{car} · {Plate}"
			: Plate;
}

// One car checked in for one day.
public class CheckIn
{
	public Guid Id { get; set; } = Guid.NewGuid();
	public Guid OrganizationId { get; set; }

	public Guid VehicleId { get; set; }
	public Vehicle Vehicle { get; set; } = null!;

	// The shop's own date, and the order the car arrived in that day (1, 2, 3...).
	public DateOnly Day { get; set; }
	public int Number { get; set; }

	public string? CustomerUserId { get; set; }
	public string CustomerName { get; set; } = string.Empty;
	public string Phone { get; set; } = string.Empty;
	public string? Email { get; set; }

	// Waiting at the shop, or dropping the car off.
	public bool Waiting { get; set; }
	public string? Notes { get; set; }

	public CheckInStatus Status { get; set; } = CheckInStatus.Arrived;

	// Set when the counter schedules the car: its place in the line-up, and
	// the estimated start (shop's local time) and length.
	public int? QueuePosition { get; set; }
	public TimeOnly? EstimatedStart { get; set; }
	public int? EstimatedMinutes { get; set; }

	public bool IsDemo { get; set; }
	public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
	public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

	public List<CheckInService> Services { get; set; } = [];

	public TimeOnly? EstimatedFinish =>
		EstimatedStart is { } start && EstimatedMinutes is { } minutes ? start.AddMinutes(minutes) : null;

	public bool IsOpen => Status is not (CheckInStatus.PickedUp or CheckInStatus.Cancelled);
}

// A service picked at check-in, copied from the list so later price changes
// don't change what the customer saw.
public class CheckInService
{
	public Guid Id { get; set; } = Guid.NewGuid();
	public Guid CheckInId { get; set; }
	public Guid? ServiceId { get; set; }

	public string Name { get; set; } = string.Empty;
	public decimal? PriceLow { get; set; }
	public decimal? PriceHigh { get; set; }
	public int? Minutes { get; set; }
}

public enum CheckInStatus
{
	// Checked in (often before opening); waiting for the counter.
	Arrived = 0,

	// Approved and in the line-up, with an estimated start.
	Scheduled = 1,

	InBay = 2,
	WaitingOnParts = 3,
	WaitingOnCustomer = 4,
	Ready = 5,

	// Gone home: off the board.
	PickedUp = 6,
	Cancelled = 7,
}

public static class CheckInStatusText
{
	public static string Label(this CheckInStatus status) => status switch
	{
		CheckInStatus.Arrived => "Checked in",
		CheckInStatus.Scheduled => "In line",
		CheckInStatus.InBay => "In the bay",
		CheckInStatus.WaitingOnParts => "Waiting on parts",
		CheckInStatus.WaitingOnCustomer => "Waiting on your OK",
		CheckInStatus.Ready => "Ready for pickup",
		CheckInStatus.PickedUp => "Picked up",
		CheckInStatus.Cancelled => "Cancelled",
		_ => status.ToString(),
	};

	public static string BadgeClass(this CheckInStatus status) => status switch
	{
		CheckInStatus.Arrived => "text-bg-secondary",
		CheckInStatus.Scheduled => "text-bg-primary",
		CheckInStatus.InBay => "text-bg-info",
		CheckInStatus.WaitingOnParts or CheckInStatus.WaitingOnCustomer => "text-bg-warning",
		CheckInStatus.Ready => "text-bg-success",
		_ => "text-bg-light",
	};
}

public static class Money
{
	// "$40–$70", "$45", "from $40", "up to $70", or null when there's no price.
	public static string? Range(decimal? low, decimal? high) => (low, high) switch
	{
		(null, null) => null,
		({ } l, { } h) when l == h => Dollars(l),
		({ } l, { } h) => $"{Dollars(l)}–{Dollars(h)}",
		({ } l, null) => $"from {Dollars(l)}",
		(null, { } h) => $"up to {Dollars(h)}",
	};

	private static string Dollars(decimal value) =>
		value == decimal.Truncate(value) ? $"${value:0}" : $"${value:0.00}";
}
