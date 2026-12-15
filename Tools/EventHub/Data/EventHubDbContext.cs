using EventHub.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using SiteEngine.Tools;

namespace EventHub.Data;

// EventHub's own tables, in the "eventhub" schema of the portal's database,
// with their own migrations history (SiteEngine/Tools/ToolDatabase.cs).
// New migration:
//   dotnet ef migrations add <Name> --project Tools/EventHub --startup-project Tools/EventHub --context EventHubDbContext -o Data/Migrations
public class EventHubDbContext(DbContextOptions<EventHubDbContext> options) : DbContext(options)
{
	public const string Schema = "eventhub";

	public DbSet<Event> Events => Set<Event>();
	public DbSet<EventTool> EventTools => Set<EventTool>();

	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		modelBuilder.HasDefaultSchema(Schema);

		modelBuilder.Entity<Event>(e =>
		{
			e.ToTable("Events");
			e.Property(x => x.Title).HasMaxLength(200).IsRequired();
			e.Property(x => x.Slug).HasMaxLength(120).IsRequired();
			e.Property(x => x.Summary).HasMaxLength(500);
			e.Property(x => x.Description).HasMaxLength(8000);
			e.Property(x => x.Location).HasMaxLength(300);
			e.Property(x => x.SourceSystem).HasMaxLength(50);
			e.Property(x => x.SourceId).HasMaxLength(200);
			e.Property(x => x.SourceUrl).HasMaxLength(500);
			e.HasIndex(x => new { x.OrganizationId, x.Slug }).IsUnique();
			e.HasIndex(x => new { x.OrganizationId, x.StartsAt });
		});

		modelBuilder.Entity<EventTool>(e =>
		{
			e.ToTable("EventTools");
			e.HasKey(x => new { x.EventId, x.ToolName });
			e.Property(x => x.ToolName).HasMaxLength(100);
			e.HasOne(x => x.Event).WithMany(x => x.Tools).HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
		});
	}
}

// Builds a fresh context from the live connection string each time, like
// WebApp's LiveConnectionDbContextFactory (the setup wizard can change it).
public sealed class EventHubDbContextFactory(IConnectionStringSource connection) : IDbContextFactory<EventHubDbContext>
{
	public EventHubDbContext CreateDbContext() =>
		new(ToolDbOptions.SqlServer<EventHubDbContext>(
			connection.Current ?? throw new InvalidOperationException("No connection string has been configured yet."),
			EventHubDbContext.Schema));
}

// Only for "dotnet ef migrations add"; never connects.
public sealed class EventHubDesignTimeFactory : IDesignTimeDbContextFactory<EventHubDbContext>
{
	public EventHubDbContext CreateDbContext(string[] args) =>
		new(ToolDbOptions.SqlServer<EventHubDbContext>("Server=.;Database=DesignTimeOnly;Trusted_Connection=True", EventHubDbContext.Schema));
}

public sealed class EventHubDatabase(IDbContextFactory<EventHubDbContext> dbFactory) : IToolDatabase
{
	public string ToolName => EventHubManifest.Name;

	public async Task MigrateAsync(CancellationToken cancellationToken = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
		await db.Database.MigrateAsync(cancellationToken);
	}
}
