using Microsoft.Extensions.Configuration;

namespace SSSKL.Infrastructure.Persistence;

/// <summary>The database the API runs on, from <c>Database:Provider</c>.</summary>
public enum DatabaseProvider
{
    /// <summary>SQL Server or Azure SQL (the default).</summary>
    SqlServer,

    /// <summary>PostgreSQL, with the migrations in SSSKL.Infrastructure.PostgreSql.</summary>
    PostgreSql,

    /// <summary>SQLite: only the test environments (integration tests, E2E) use it.</summary>
    Sqlite
}

public static class DatabaseProviders
{
    public const string ConfigurationKey = "Database:Provider";

    /// <summary>The assembly that holds the PostgreSQL migrations.</summary>
    public const string PostgreSqlMigrationsAssembly = "SSSKL.Infrastructure.PostgreSql";

    /// <summary>
    /// The configured provider: <c>SqlServer</c> (default), <c>PostgreSql</c> (also <c>Postgres</c>, <c>Npgsql</c>)
    /// or <c>Sqlite</c>; <paramref name="fallback"/> when nothing is set.
    /// </summary>
    /// <exception cref="InvalidOperationException">The value is not a known provider.</exception>
    public static DatabaseProvider Get(IConfiguration configuration, DatabaseProvider fallback = DatabaseProvider.SqlServer)
    {
        var value = configuration[ConfigurationKey];
        if (string.IsNullOrWhiteSpace(value)) return fallback;

        return value.Trim().ToLowerInvariant() switch
        {
            "sqlserver" or "mssql" or "azuresql" => DatabaseProvider.SqlServer,
            "postgresql" or "postgres" or "npgsql" => DatabaseProvider.PostgreSql,
            "sqlite" => DatabaseProvider.Sqlite,
            _ => throw new InvalidOperationException(
                $"Unknown {ConfigurationKey} '{value}'. Use SqlServer or PostgreSql.")
        };
    }
}
