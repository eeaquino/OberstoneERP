using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using OberstoneERP.Data;

namespace OberstoneERP.Infrastructure.Setup;

/// <summary>Migration tooling builds the model without starting messaging or modifying a database.</summary>
public sealed class OberstoneDesignTimeDbContextFactory : IDesignTimeDbContextFactory<OberstoneDbContext>
{
    public OberstoneDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("OberstoneERP/appsettings.json", optional: true)
            .AddEnvironmentVariables()
            .Build();
        var options = new DbContextOptionsBuilder<OberstoneDbContext>();
        var connection = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Provide ConnectionStrings__DefaultConnection for design-time tooling.");
        switch ((configuration["Database:Provider"] ?? "SqlServer").ToLowerInvariant())
        {
            case "sqlserver": options.UseOberstoneSqlServer(connection); break;
            case "postgresql": options.UseOberstonePostgreSql(connection); break;
            case "mysql": options.UseOberstoneMySql(connection, new MySqlServerVersion(new Version(configuration["Database:ServerVersion"] ?? "8.0.36"))); break;
            case "sqlite": options.UseSqlite(connection).ConfigureGuidStorage("TEXT"); break;
            default: throw new InvalidOperationException("Unsupported migration provider.");
        }
        return new OberstoneDbContext(options.Options);
    }
}
