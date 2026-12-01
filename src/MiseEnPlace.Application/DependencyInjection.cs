using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MiseEnPlace.Application.Common.Behaviors;
using MiseEnPlace.Application.Common.Options;

namespace MiseEnPlace.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var assembly = typeof(DependencyInjection).Assembly;
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(assembly);
            // Logging va por fuera: así también mide el tiempo de validación.
            cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });
        services.AddValidatorsFromAssembly(assembly);
        services.Configure<KitchenPassOptions>(configuration.GetSection(KitchenPassOptions.SectionName));
        services.TryAddSingleton(TimeProvider.System);

        return services;
    }
}
