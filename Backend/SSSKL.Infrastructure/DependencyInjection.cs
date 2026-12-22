using System.Net;
using Azure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Entities;
using SSSKL.Infrastructure.Agents;
using SSSKL.Infrastructure.Hosting;
using SSSKL.Infrastructure.Persistence;
using SSSKL.Infrastructure.Persistence.Repositories;
using SSSKL.Infrastructure.Services;
using SSSKL.Infrastructure.Services.Push;
using SSSKL.Infrastructure.Services.WhatsApp;

namespace SSSKL.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    public static IHostApplicationBuilder AddInfrastructure(this IHostApplicationBuilder builder)
    {
        builder.AddPersistence();

        // Storage:Provider picks the store for uploaded files (see BlobStorageProvider). Local files need no
        // Azure client, so the Azure settings in appsettings.json (Storage:ServiceUri) are then ignored.
        if (BlobStorageProvider.UsesLocalFiles(builder.Configuration, builder.Environment))
        {
            builder.Services.AddSingleton<IBlobStorageAgent, LocalFileBlobStorageAgent>();
        }
        else
        {
            builder.AddBlobStorage();
            builder.Services.AddSingleton<IBlobStorageAgent, BlobStorageAgent>();
        }

        builder.Services
            .AddGlobalSettingsCache()
            .AddRepositories()
            // Implement a proper IEmailSender using SMTP
            .AddTransient<IEmailSender<ApplicationUser>, SmtpEmailSender>()
            .AddTransient<ISecurityAlertSender, SmtpEmailSender>()
            .AddTransient<IAdminAlertSender, SmtpEmailSender>()
            .AddTransient<IWebPushService, WebPushService>()
            .AddHttpClient()
            .AddTurnstile()
            .AddPlaceSearch()
            .AddNativePush()
            .AddWhatsApp();

        return builder;
    }

    private static void AddPersistence(this IHostApplicationBuilder builder)
    {
        // Test environments (integration tests, E2E) run on SQLite unless Database:Provider says PostgreSql (to run
        // the E2E suite against PostgreSQL). The connection string is read when the context is built, so
        // WebApplicationFactory configuration overrides are applied.
        var testLike = builder.Environment.IsTestLike();
        var provider = DatabaseProviders.Get(builder.Configuration, testLike ? DatabaseProvider.Sqlite : DatabaseProvider.SqlServer);

        switch (provider)
        {
            case DatabaseProvider.Sqlite:
                if (!testLike)
                {
                    throw new InvalidOperationException("SQLite is only supported in the test environments.");
                }
                builder.Services.AddDbContextFactory<ApplicationDbContext>((sp, options) =>
                {
                    var sqliteConnectionString = sp.GetRequiredService<IConfiguration>().GetConnectionString("db")
                        ?? throw new InvalidOperationException(
                            $"ConnectionStrings:db is required in the {builder.Environment.EnvironmentName} environment.");
                    options.UseSqlite(sqliteConnectionString)
                        .AddInterceptors(new SqliteFunctionsInterceptor());
                });
                return;

            case DatabaseProvider.PostgreSql:
                AddPostgreSql(builder);
                return;

            default:
                AddSqlServer(builder);
                return;
        }
    }

    private static void AddSqlServer(IHostApplicationBuilder builder)
    {
        var connectionString = (builder.Environment.IsProduction() ? builder.Configuration["AZURE_SQL_CONNECTIONSTRING"] : null)
                              ?? builder.Configuration.GetConnectionString("db")
                              ?? builder.Configuration.GetConnectionString("DefaultConnection");

        builder.Services.AddDbContextFactory<ApplicationDbContext>(options =>
        {
            options.UseSqlServer(connectionString, sql =>
            {
                // Retry on Azure SQL transient/throttling errors instead of failing outright
                sql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorNumbersToAdd: null);
                // Avoid Cartesian-product row bloat from multi-Include queries
                sql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
            });
        });
        builder.EnrichSqlServerDbContext<ApplicationDbContext>();
    }

    private static void AddPostgreSql(IHostApplicationBuilder builder)
    {
        // DateTime columns are "timestamp without time zone", like SQL Server's datetime2: the app stores UTC and
        // local times without a kind, which Npgsql's default timestamptz mapping would refuse.
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

        // Read when the context is built, so test configuration overrides apply (E2E on PostgreSQL).
        builder.Services.AddDbContextFactory<ApplicationDbContext>((sp, options) =>
        {
            var configuration = sp.GetRequiredService<IConfiguration>();
            var connectionString = configuration.GetConnectionString("db")
                                  ?? configuration.GetConnectionString("DefaultConnection")
                                  ?? throw new InvalidOperationException("ConnectionStrings:db is required for PostgreSQL.");
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsAssembly(DatabaseProviders.PostgreSqlMigrationsAssembly);
                npgsql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorCodesToAdd: null);
                npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
            });
        });
        builder.EnrichNpgsqlDbContext<ApplicationDbContext>(settings => settings.DisableRetry = true);
    }

    private static void AddBlobStorage(this IHostApplicationBuilder builder)
    {
        var storageSection = builder.Configuration.GetSection("Storage");
        var storageConnectionString = storageSection["ConnectionString"];
        var storageServiceUri = storageSection["ServiceUri"];

        var connectionStringBlobs = builder.Configuration.GetConnectionString("blobs");

        if (!string.IsNullOrWhiteSpace(connectionStringBlobs))
        {
            // Default Aspire-compatible behavior, looking for a connection named "blobs"
            builder.AddAzureBlobServiceClient("blobs");
        }
        else if (!string.IsNullOrWhiteSpace(storageConnectionString))
        {
            builder.Services.AddAzureClients(clientBuilder => clientBuilder.AddBlobServiceClient(storageConnectionString));
        }
        else if (!string.IsNullOrWhiteSpace(storageServiceUri))
        {
            builder.Services.AddAzureClients(clientBuilder =>
            {
                clientBuilder.AddBlobServiceClient(new Uri(storageServiceUri));
                clientBuilder.UseCredential(new DefaultAzureCredential());
            });
        }
        else
        {
            return;
        }

        // Only check blob storage once we know a BlobServiceClient is registered
        builder.Services.AddHealthChecks().AddCheck<BlobStorageHealthCheck>("blob-storage", tags: ["ready"]);
    }

    /// <summary>The settings table is read on most requests, so all settings are kept in memory (see GlobalSettingsCache).</summary>
    private static IServiceCollection AddGlobalSettingsCache(this IServiceCollection services)
    {
        services.AddOptions<GlobalSettingsCacheOptions>().BindConfiguration(GlobalSettingsCacheOptions.SectionName);
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IGlobalSettingsCache, GlobalSettingsCache>();
        return services;
    }

    private static IServiceCollection AddTurnstile(this IServiceCollection services)
    {
        services.AddOptions<TurnstileOptions>().BindConfiguration(TurnstileOptions.SectionName);
        services.AddHttpClient<ITurnstileService, TurnstileService>(client => client.Timeout = TimeSpan.FromSeconds(10));
        return services;
    }

    /// <summary>The event form's location search (Google Places API (New); section Places).</summary>
    private static IServiceCollection AddPlaceSearch(this IServiceCollection services)
    {
        services.AddOptions<PlaceSearchOptions>()
            .BindConfiguration(PlaceSearchOptions.SectionName)
            .Configure<IConfiguration>((options, configuration) =>
            {
                if (configuration["WEBSITE_DOMAIN"] is { Length: > 0 } domain) options.WebsiteDomain = domain;
            });
        services.AddHttpClient<IPlaceSearch, GooglePlaceSearch>(client => client.Timeout = TimeSpan.FromSeconds(10));
        return services;
    }

    /// <summary>App push (FCM, APNs). Each platform is skipped while its credentials (section Push) are missing.</summary>
    private static IServiceCollection AddNativePush(this IServiceCollection services)
    {
        services.AddOptions<PushOptions>().BindConfiguration(PushOptions.SectionName);
        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpClient(ApnsPushSender.HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(15);
            client.DefaultRequestVersion = HttpVersion.Version20;
            client.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionExact;
        });
        services.AddSingleton<IPlatformPushSender, FcmPushSender>();
        services.AddSingleton<IPlatformPushSender, ApnsPushSender>();
        services.AddTransient<INativePushService, NativePushService>();
        return services;
    }

    /// <summary>
    /// WhatsApp payment requests (section WhatsApp). No retries: Meta has no idempotency key, so a retried POST
    /// could send the same request twice.
    /// </summary>
    private static IServiceCollection AddWhatsApp(this IServiceCollection services)
    {
        services.AddOptions<WhatsAppOptions>().BindConfiguration(WhatsAppOptions.SectionName);
        // ServiceDefaults adds the standard resilience handler (with retries) to every client; take it off this one.
#pragma warning disable EXTEXP0001 // Experimental, but the only way to undo ConfigureHttpClientDefaults for one client
        services.AddHttpClient<IWhatsAppSender, WhatsAppCloudSender>(client => client.Timeout = TimeSpan.FromSeconds(20))
            .RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001
        return services;
    }

    private static IServiceCollection AddRepositories(this IServiceCollection services)
    {
        return services
            .AddTransient<IApplicationUserRepository, ApplicationUserRepository>()
            .AddTransient<IOldUserMigrationRepository, OldUserMigrationRepository>()
            .AddTransient<IOrderRepository, OrderRepository>()
            .AddTransient<IOrderCorrectionRepository, OrderCorrectionRepository>()
            .AddTransient<IAuditRepository, AuditRepository>()
            .AddTransient<IProductRepository, ProductRepository>()
            .AddTransient<IProductCategoryRepository, ProductCategoryRepository>()
            .AddTransient<IProductWishRepository, ProductWishRepository>()
            .AddTransient<ILiveDisplayMemeRepository, LiveDisplayMemeRepository>()
            .AddTransient<ITopUpRepository, TopUpRepository>()
            .AddTransient<ISaldoTransferRepository, SaldoTransferRepository>()
            .AddTransient<ISaldoHistoryRepository, SaldoHistoryRepository>()
            .AddTransient<IYearInReviewRepository, YearInReviewRepository>()
            .AddTransient<IAnnouncementRepository, AnnouncementRepository>()
            .AddTransient<IAchievementRepository, AchievementRepository>()
            .AddTransient<IEventRepository, EventRepository>()
            .AddTransient<IEventBringItemRepository, EventBringItemRepository>()
            .AddTransient<IEventPollRepository, EventPollRepository>()
            .AddTransient<IQuoteRepository, QuoteRepository>()
            .AddTransient<IUserStatRepository, UserStatRepository>()
            .AddTransient<IProductUserStatRepository, ProductUserStatRepository>()
            .AddTransient<IGlobalSettingRepository, GlobalSettingRepository>()
            .AddTransient<IRoleRepository, RoleRepository>()
            .AddTransient<IBlobStorageItemRepository, BlobStorageItemRepository>()
            .AddTransient<IUserImageRepository, UserImageRepository>()
            .AddTransient<INotificationRepository, NotificationRepository>()
            .AddTransient<IPushSubscriptionRepository, PushSubscriptionRepository>()
            .AddTransient<IDevicePushTokenRepository, DevicePushTokenRepository>()
            .AddTransient<INotificationPreferenceRepository, NotificationPreferenceRepository>()
            .AddTransient<IReactionRepository, ReactionRepository>();
    }
}
