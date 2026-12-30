using System.Reflection;
using Innoventity.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Innoventity.API.Tests.Integration.Persistence;

/// <summary>
/// Guards against migrations that compile but that EF Core cannot discover.
/// EF finds a migration through the [Migration] and [DbContext] attributes, which live in the
/// generated *.Designer.cs half of the class. If that file is missing from source control,
/// `dotnet ef database update` silently skips the migration and still exits 0.
/// </summary>
public class MigrationDiscoveryTests
{
    [Fact]
    public void EveryMigrationClass_IsDiscoverableByEfCore()
    {
        var migrationClasses = typeof(AppDbContext).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(Migration)) && !t.IsAbstract)
            .ToList();
        Assert.NotEmpty(migrationClasses);

        var undiscoverable = migrationClasses
            .Where(t => t.GetCustomAttribute<MigrationAttribute>() is null
                     || t.GetCustomAttribute<DbContextAttribute>()?.ContextType != typeof(AppDbContext))
            .Select(t => t.Name)
            .ToList();

        Assert.True(undiscoverable.Count == 0,
            $"EF Core cannot discover these migrations (is their .Designer.cs committed?): {string.Join(", ", undiscoverable)}");

        // Reads migrations from the assembly only; no database connection is opened.
        using var context = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=unused").Options);
        Assert.Equal(migrationClasses.Count, context.Database.GetMigrations().Count());
    }
}
