using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using ShopQueue.Models;
using SiteEngine.Tools;

namespace ShopQueue.Data;

// Shop Queue's own tables, in the "shopqueue" schema of the portal's
// database, with their own migrations history (SiteEngine/Tools/ToolDatabase.cs).
// New migration:
//   dotnet ef migrations add <Name> --project Tools/ShopQueue --startup-project Tools/ShopQueue --context ShopQueueDbContext -o Data/Migrations
public class ShopQueueDbContext(DbContextOptions<ShopQueueDbContext> options) : DbContext(options)
{
	public const string Schema = "shopqueue";

	public DbSet<ShopService> Services => Set<ShopService>();
	public DbSet<Vehicle> Vehicles => Set<Vehicle>();
	public DbSet<CheckIn> CheckIns => Set<CheckIn>();
	public DbSet<CheckInService> CheckInServices => Set<CheckInService>();

	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		modelBuilder.HasDefaultSchema(Schema);

		modelBuilder.Entity<ShopService>(e =>
		{
			e.ToTable("Services");
			e.Property(x => x.Name).HasMaxLength(120).IsRequired();
			e.Property(x => x.PriceLow).HasPrecision(10, 2);
			e.Property(x => x.PriceHigh).HasPrecision(10, 2);
			e.HasIndex(x => new { x.OrganizationId, x.SortOrder });
		});

		modelBuilder.Entity<Vehicle>(e =>
		{
			e.ToTable("Vehicles");
			e.Property(x => x.OwnerUserId).HasMaxLength(450);
			e.Property(x => x.OwnerEmail).HasMaxLength(256);
			e.Property(x => x.Plate).HasMaxLength(12).IsRequired();
			e.Property(x => x.Make).HasMaxLength(60);
			e.Property(x => x.Model).HasMaxLength(60);
			e.Property(x => x.Vin).HasMaxLength(17);
			e.HasIndex(x => new { x.OrganizationId, x.OwnerUserId });
			e.HasIndex(x => new { x.OrganizationId, x.Plate });
		});

		modelBuilder.Entity<CheckIn>(e =>
		{
			e.ToTable("CheckIns");
			e.Property(x => x.CustomerUserId).HasMaxLength(450);
			e.Property(x => x.CustomerName).HasMaxLength(120).IsRequired();
			e.Property(x => x.Phone).HasMaxLength(30).IsRequired();
			e.Property(x => x.Email).HasMaxLength(256);
			e.Property(x => x.Notes).HasMaxLength(1000);
			e.HasOne(x => x.Vehicle).WithMany().HasForeignKey(x => x.VehicleId).OnDelete(DeleteBehavior.Restrict);
			e.HasIndex(x => new { x.OrganizationId, x.Day, x.Number });
			e.HasIndex(x => new { x.OrganizationId, x.CustomerUserId });
		});

		modelBuilder.Entity<CheckInService>(e =>
		{
			e.ToTable("CheckInServices");
			e.Property(x => x.Name).HasMaxLength(120).IsRequired();
			e.Property(x => x.PriceLow).HasPrecision(10, 2);
			e.Property(x => x.PriceHigh).HasPrecision(10, 2);
			e.HasOne<CheckIn>().WithMany(x => x.Services).HasForeignKey(x => x.CheckInId).OnDelete(DeleteBehavior.Cascade);
		});
	}
}

// Builds a fresh context from the live connection string each time, like
// WebApp's LiveConnectionDbContextFactory (the setup wizard can change it).
public sealed class ShopQueueDbContextFactory(IConnectionStringSource connection) : IDbContextFactory<ShopQueueDbContext>
{
	public ShopQueueDbContext CreateDbContext() =>
		new(ToolDbOptions.SqlServer<ShopQueueDbContext>(
			connection.Current ?? throw new InvalidOperationException("No connection string has been configured yet."),
			ShopQueueDbContext.Schema));
}

// Only for "dotnet ef migrations add"; never connects.
public sealed class ShopQueueDesignTimeFactory : IDesignTimeDbContextFactory<ShopQueueDbContext>
{
	public ShopQueueDbContext CreateDbContext(string[] args) =>
		new(ToolDbOptions.SqlServer<ShopQueueDbContext>("Server=.;Database=DesignTimeOnly;Trusted_Connection=True", ShopQueueDbContext.Schema));
}

public sealed class ShopQueueDatabase(IDbContextFactory<ShopQueueDbContext> dbFactory) : IToolDatabase
{
	public string ToolName => ShopQueueManifest.Name;

	public async Task MigrateAsync(CancellationToken cancellationToken = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
		await db.Database.MigrateAsync(cancellationToken);
	}
}
