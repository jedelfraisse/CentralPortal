using Microsoft.EntityFrameworkCore;

namespace SiteEngine.Tools;

// Tool-owned data (md/ToolsArchitecture.md, Open Question 1, decided (a)):
// a tool that stores data has its own DbContext in the same database, in its
// own SQL schema (e.g. "eventhub"), with its own migrations history table in
// that schema. Its tables never mix with AppDbContext's, and its migrations
// are made in the tool's project:
//   dotnet ef migrations add <Name> --project Tools/<Tool> --startup-project Tools/<Tool> --context <Tool>DbContext
// Cross-context links (OrganizationId) are plain ids, not foreign keys.

// The live connection string. WebApp's SetupConnectionStringProvider
// implements it, so tool contexts follow the setup wizard like AppDbContext.
public interface IConnectionStringSource
{
	string? Current { get; }
}

// Registered by a tool that has tables; WebApp runs every one at startup,
// after AppDbContext's own migrations.
public interface IToolDatabase
{
	string ToolName { get; }
	Task MigrateAsync(CancellationToken cancellationToken = default);
}

public static class ToolDbOptions
{
	public static DbContextOptions<TContext> SqlServer<TContext>(string connectionString, string schema)
		where TContext : DbContext =>
		new DbContextOptionsBuilder<TContext>()
			.UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", schema))
			.Options;
}
