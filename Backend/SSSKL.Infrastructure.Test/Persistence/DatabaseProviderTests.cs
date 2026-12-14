using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SSSKL.Domain.Entities;
using SSSKL.Infrastructure.Persistence;
using SSSKL.Infrastructure.Persistence.Repositories;
using SSSKL.Infrastructure.Test.Util;

namespace SSSKL.Infrastructure.Test.Persistence;

[TestClass]
public class DatabaseProviderTests
{
    // Set to a PostgreSQL server (CI starts one) to run the tests that need a real database; they are
    // inconclusive otherwise. The tests create and drop their own database on it.
    private const string PostgresConnectionVariable = "SSSKL_TEST_POSTGRES";

    [ClassInitialize]
    public static void ClassInitialize(TestContext _) =>
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

    [TestMethod]
    [DataRow(null, DatabaseProvider.SqlServer)]
    [DataRow("", DatabaseProvider.SqlServer)]
    [DataRow("SqlServer", DatabaseProvider.SqlServer)]
    [DataRow("postgresql", DatabaseProvider.PostgreSql)]
    [DataRow("Postgres", DatabaseProvider.PostgreSql)]
    [DataRow("Npgsql", DatabaseProvider.PostgreSql)]
    [DataRow("Sqlite", DatabaseProvider.Sqlite)]
    public void Get_ReadsTheProvider(string? value, DatabaseProvider expected)
    {
        var configuration = Configuration(value);

        DatabaseProviders.Get(configuration).Should().Be(expected);
    }

    [TestMethod]
    public void Get_UsesTheFallbackWhenNothingIsSet()
    {
        DatabaseProviders.Get(Configuration(null), DatabaseProvider.Sqlite).Should().Be(DatabaseProvider.Sqlite);
    }

    [TestMethod]
    public void Get_RefusesAnUnknownProvider()
    {
        var act = () => DatabaseProviders.Get(Configuration("Oracle"));

        act.Should().Throw<InvalidOperationException>().WithMessage("*Oracle*");
    }

    [TestMethod]
    public void SqlServerMigrations_MatchTheModel()
    {
        using var context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=unused;Database=unused")
            .UseApplicationServiceProvider(AppServices)
            .Options);

        context.Database.HasPendingModelChanges().Should().BeFalse(
            "a model change needs a SQL Server migration in SSSKL.Infrastructure");
    }

    [TestMethod]
    public void PostgreSqlMigrations_MatchTheModel()
    {
        using var context = new ApplicationDbContext(PostgresOptions("Host=unused;Database=unused"));

        context.Database.HasPendingModelChanges().Should().BeFalse(
            "a model change also needs a PostgreSQL migration in SSSKL.Infrastructure.PostgreSql");
    }

    [TestMethod]
    public void PostgreSqlModel_UsesPostgreSqlDefaults()
    {
        using var context = new ApplicationDbContext(PostgresOptions("Host=unused;Database=unused"));

        var defaults = context.Model.GetEntityTypes()
            .SelectMany(e => e.GetProperties())
            .Select(p => p.GetDefaultValueSql())
            .Where(sql => sql != null)
            .ToList();

        defaults.Should().NotBeEmpty();
        defaults.Should().NotContain(sql => sql!.Contains("GETDATE") || sql.Contains("GETUTCDATE"));
    }

    [TestMethod]
    public async Task PostgreSql_MigratesAndUpsertsDevicePushTokens()
    {
        var server = Environment.GetEnvironmentVariable(PostgresConnectionVariable);
        if (string.IsNullOrWhiteSpace(server))
        {
            Assert.Inconclusive($"Set {PostgresConnectionVariable} to a PostgreSQL connection string to run this test.");
        }

        var database = $"ssskl_test_{Guid.NewGuid():N}";
        var options = PostgresOptions($"{server};Database={database}");
        await using (var setup = new ApplicationDbContext(options))
        {
            await setup.Database.MigrateAsync();
        }

        try
        {
            var factory = new MockDbContextFactory(options);
            await using (var seed = new ApplicationDbContext(options))
            {
                seed.Users.AddRange(
                    new ApplicationUser { Id = "u1", UserName = "u1", Name = "Een", Surname = "Lid" },
                    new ApplicationUser { Id = "u2", UserName = "u2", Name = "Twee", Surname = "Lid" });
                await seed.SaveChangesAsync();
            }

            var repository = new DevicePushTokenRepository(factory);
            await repository.Upsert("u1", "token-1", DevicePlatform.Android);
            await repository.Upsert("u2", "token-1", DevicePlatform.Ios);

            await using var check = new ApplicationDbContext(options);
            var tokens = await check.DevicePushToken.ToListAsync();
            tokens.Should().ContainSingle();
            tokens[0].UserId.Should().Be("u2");
            tokens[0].Platform.Should().Be(DevicePlatform.Ios);
        }
        finally
        {
            await using var cleanup = new ApplicationDbContext(options);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    private static DbContextOptions<ApplicationDbContext> PostgresOptions(string connectionString) =>
        new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsAssembly(DatabaseProviders.PostgreSqlMigrationsAssembly))
            .UseApplicationServiceProvider(AppServices)
            .Options;

    // The Identity tables depend on the schema version the API configures (passkeys need version 3).
    private static readonly IServiceProvider AppServices = new ServiceCollection()
        .Configure<IdentityOptions>(options => options.Stores.SchemaVersion = IdentitySchemaVersions.Version3)
        .BuildServiceProvider();

    private static IConfiguration Configuration(string? provider) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [DatabaseProviders.ConfigurationKey] = provider })
            .Build();
}
