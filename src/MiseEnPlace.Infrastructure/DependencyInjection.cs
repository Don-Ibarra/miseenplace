using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Common.Options;
using MiseEnPlace.Infrastructure.Identity;
using MiseEnPlace.Infrastructure.Persistence;
using MiseEnPlace.Infrastructure.Persistence.Repositories;
using MiseEnPlace.Infrastructure.RealTime;

namespace MiseEnPlace.Infrastructure;

/// <remarks>
/// No registra <see cref="IKitchenPassNotifier"/>: lo hace Presentation con
/// <c>SignalRKitchenPassNotifier&lt;KitchenPassHub&gt;</c>.
/// </remarks>
public static class DependencyInjection
{
    public const string ConnectionStringName = "MiseEnPlace";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddDbContext<MiseEnPlaceDbContext>(options =>
        {
            // Sin valor por defecto en appsettings: falla al primer uso, no al registrar, para que los tests
            // puedan inyectar la cadena del contenedor antes de que se resuelva el contexto.
            var connectionString = configuration.GetConnectionString(ConnectionStringName)
                ?? throw new InvalidOperationException(
                    $"Falta ConnectionStrings:{ConnectionStringName} (variable ConnectionStrings__{ConnectionStringName}).");
            options.UseNpgsql(connectionString,
                npgsql => npgsql.MigrationsHistoryTable(MiseEnPlaceDbContext.MigrationsHistoryTable));
        });
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IRecipeRepository, RecipeRepository>();
        services.AddScoped<IKitchenSessionRepository, KitchenSessionRepository>();
        services.AddScoped<DemoDataSeeder>();

        services.AddHealthChecks().AddDbContextCheck<MiseEnPlaceDbContext>("db", tags: ["ready"]);

        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(o => SigningKeyProvider.IsValidKey(o.SigningKey),
                $"Jwt:SigningKey tiene que ser Base64 de al menos {JwtOptions.MinimumSigningKeyBytes} bytes.")
            .Validate<IHostEnvironment>((o, env) => !env.IsProduction() || !string.IsNullOrWhiteSpace(o.SigningKey),
                "Jwt:SigningKey es obligatoria en Production.")
            .Validate(o => o.AccessTokenLifetimeMinutes > 0, "Jwt:AccessTokenLifetimeMinutes tiene que ser positivo.")
            .ValidateOnStart();
        services.AddSingleton<SigningKeyProvider>();
        services.AddSingleton<DemoTokenIssuer>();
        services.TryAddSingleton(TimeProvider.System);

        var kitchenPass = configuration.GetSection(KitchenPassOptions.SectionName).Get<KitchenPassOptions>()
            ?? new KitchenPassOptions();
        if (kitchenPass.TickerEnabled)
        {
            services.AddHostedService<KitchenPassTickerService>();
        }

        return services;
    }
}
