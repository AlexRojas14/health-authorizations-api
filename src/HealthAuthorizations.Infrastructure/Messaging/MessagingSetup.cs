using HealthAuthorizations.Infrastructure.Diagnostics;
using HealthAuthorizations.Infrastructure.Messaging.Outbox;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HealthAuthorizations.Infrastructure.Messaging;

internal static class MessagingSetup
{
    /// <summary>
    /// The outbox interceptor is always registered, so events are stored with every change.
    /// The background publisher only runs when <c>Messaging:Enabled</c> is true.
    /// </summary>
    public static IServiceCollection AddMessaging(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddScoped<Application.Abstractions.ICorrelationContext, NullCorrelationContext>();
        services.AddScoped<OutboxInterceptor>();

        services.AddOptions<MessagingOptions>()
            .Bind(configuration.GetSection(MessagingOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(
                o => !o.Enabled || !string.IsNullOrWhiteSpace(o.RabbitMq.Password),
                "Messaging:RabbitMq:Password is required when messaging is enabled.")
            .ValidateOnStart();

        services.AddMetrics();
        services.TryAddSingleton<OutboxMetrics>();
        services.TryAddSingleton<IEventPublisher, RabbitMqEventPublisher>();
        services.AddSingleton<OutboxProcessor>();

        if (configuration.GetValue<bool>($"{MessagingOptions.SectionName}:{nameof(MessagingOptions.Enabled)}"))
        {
            services.AddHostedService<OutboxBackgroundService>();
        }

        return services;
    }
}
