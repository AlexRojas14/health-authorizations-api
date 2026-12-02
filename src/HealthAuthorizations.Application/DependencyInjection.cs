using System.Globalization;
using FluentValidation;
using HealthAuthorizations.Application.Authorizations.Common;
using HealthAuthorizations.Application.Common.Behaviors;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HealthAuthorizations.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Configuration key of the Lucky Penny Software license (MediatR and AutoMapper,
    /// free Community edition). It can also come from the <c>LUCKYPENNY_LICENSE_KEY</c>
    /// environment variable; without a key both libraries work and only log a warning.
    /// </summary>
    public const string LicenseKeySetting = "LuckyPennySoftware:LicenseKey";

    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        var assembly = typeof(DependencyInjection).Assembly;
        var licenseKey = configuration[LicenseKeySetting];

        services.AddMediatR(cfg =>
        {
            if (!string.IsNullOrWhiteSpace(licenseKey))
            {
                cfg.LicenseKey = licenseKey;
            }

            cfg.RegisterServicesFromAssembly(assembly);
            cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        services.AddAutoMapper(
            cfg =>
            {
                if (!string.IsNullOrWhiteSpace(licenseKey))
                {
                    cfg.LicenseKey = licenseKey;
                }
            },
            assembly);

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);
        ValidatorOptions.Global.LanguageManager.Culture = CultureInfo.GetCultureInfo("es");

        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<AuthorizationDataLoader>();
        services.AddScoped<AuthorizationReader>();

        return services;
    }
}
