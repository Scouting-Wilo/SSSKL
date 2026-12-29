using Mediator;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SSSKL.Application.Behaviors;
using SSSKL.Application.Events;
using SSSKL.Application.Features.Orders.Export;
using SSSKL.Application.Features.Quotes;
using SSSKL.Application.Features.Users.Stats;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Events;
using SSSKL.Contracts.Services;

namespace SSSKL.Application;

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        // Mediator generates the dispatch code at compile time, so these options must be compile-time constants.
        // Handlers are transient because they use scoped repositories.
        services.AddMediator((MediatorOptions options) =>
        {
            options.ServiceLifetime = ServiceLifetime.Transient;
            options.PipelineBehaviors = [typeof(LoggingBehavior<,>)];
            options.NotificationPublisherType = typeof(ResilientNotificationPublisher);
        });

        services.TryAddSingleton(TimeProvider.System);

        return services
            .AddSingleton<StatsRecalculationJob>()
            .AddSingleton<OrderCsvExportJob>()
            .AddTransient<IUserNotifier, UserNotifier>()
            // The API replaces this with the background dispatcher outside the test environments (Program.cs)
            .AddTransient<IPushDispatcher, InlinePushDispatcher>()
            .AddTransient<IAchievementAwarder, AchievementAwarder>()
            .AddTransient<IFeatureSwitches, FeatureSwitches>()
            .AddTransient<IPushWarnings, PushWarnings>()
            .AddTransient<IUserRoleProvider, UserRoleProvider>()
            .AddTransient<IAuditLog, AuditLog>()
            .AddTransient<IAdminAlerts, AdminAlerts>()
            .AddTransient<QuoteAccess>()
            .AddTransient<Features.Reactions.ReactionAccess>()
            .AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
    }
}
