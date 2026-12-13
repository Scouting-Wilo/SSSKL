using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SSSKL.Application.Behaviors;
using SSSKL.Application.Events;
using SSSKL.Application.Features.Orders.Export;
using SSSKL.Application.Features.Quotes;
using SSSKL.Application.Features.Users.Stats;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Events;

namespace SSSKL.Application;

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddMediatR(cfg =>
        {
            cfg.LicenseKey = configuration["MediatR:LicenseKey"];
            cfg.RegisterServicesFromAssembly(typeof(ApplicationServiceCollectionExtensions).Assembly);
            cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
            cfg.NotificationPublisherType = typeof(ResilientNotificationPublisher);
        });

        services.TryAddSingleton(TimeProvider.System);

        return services
            .AddSingleton<StatsRecalculationJob>()
            .AddSingleton<OrderCsvExportJob>()
            .AddTransient<IUserNotifier, UserNotifier>()
            .AddTransient<IAchievementAwarder, AchievementAwarder>()
            .AddTransient<IPushWarnings, PushWarnings>()
            .AddTransient<IUserRoleProvider, UserRoleProvider>()
            .AddTransient<IAuditLog, AuditLog>()
            .AddTransient<IAdminAlerts, AdminAlerts>()
            .AddTransient<QuoteAccess>()
            .AddTransient<Features.Reactions.ReactionAccess>()
            .AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
    }
}
