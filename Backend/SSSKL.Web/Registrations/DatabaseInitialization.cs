using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SSSKL.Domain.Constants;
using SSSKL.Infrastructure.Hosting;
using SSSKL.Infrastructure.Persistence;

namespace SSSKL.Web.Registrations;

public static class DatabaseInitialization
{
    // Applies migrations (the SQL Server or PostgreSQL ones, by Database:Provider), or creates the SQLite schema in test environments) and seeds the protected roles.
    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();

        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (app.Environment.IsE2E())
        {
            // Every E2E run starts from a fresh, seeded database.
            E2EGuard.EnsureNotHosted();
            await db.Database.EnsureDeletedAsync();
            // SQLite gets its schema from the model; on PostgreSQL (Database:Provider) the run also tests the
            // PostgreSQL migrations.
            if (db.Database.IsSqlite())
                await db.Database.EnsureCreatedAsync();
            else
                await db.Database.MigrateAsync();
        }
        else if (app.Environment.IsIntegrationTest())
        {
            // SQLite schema for integration tests; the SQL Server migrations don't apply to it.
            await db.Database.EnsureCreatedAsync();
        }
        else
        {
            await db.Database.MigrateAsync();
        }

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.AllProtected)
        {
            var exists = await roleManager.RoleExistsAsync(role);
            if (!exists)
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        if (app.Environment.IsE2E())
        {
            // E2E:DemoData swaps the Playwright fixtures for realistic data (store screenshots).
            if (app.Configuration.GetValue<bool>("E2E:DemoData"))
                await DemoDataSeeder.SeedAsync(scope.ServiceProvider);
            else
                await E2ESeeder.SeedAsync(scope.ServiceProvider);
        }
    }
}
