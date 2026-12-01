using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace MiseEnPlace.Infrastructure.Persistence;

/// <summary>Migraciones y datos demo al arrancar, según <c>Database:ApplyMigrationsOnStartup</c> y <c>Seed:DemoData</c>.</summary>
public static partial class DatabaseInitializer
{
    public const int MaxMigrationAttempts = 10;

    private static readonly TimeSpan RetryStep = TimeSpan.FromSeconds(2);

    public static async Task InitializeAsync(IServiceProvider services, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(services);

        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var configuration = provider.GetRequiredService<IConfiguration>();
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseInitializer));

        if (configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
        {
            await MigrateWithRetryAsync(provider.GetRequiredService<MiseEnPlaceDbContext>(),
                provider.GetRequiredService<TimeProvider>(), logger, ct);
        }

        if (configuration.GetValue<bool>("Seed:DemoData"))
        {
            await provider.GetRequiredService<DemoDataSeeder>().SeedAsync(ct);
        }
    }

    private static async Task MigrateWithRetryAsync(MiseEnPlaceDbContext dbContext, TimeProvider timeProvider,
        ILogger logger, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await dbContext.Database.MigrateAsync(ct);
                return;
            }
            // En compose la API puede arrancar antes de que PostgreSQL acepte conexiones.
            catch (NpgsqlException ex) when (ex.IsTransient && attempt < MaxMigrationAttempts)
            {
                var delay = RetryStep * attempt;
                LogMigrationRetry(logger, attempt, MaxMigrationAttempts, delay.TotalSeconds, ex);
                await Task.Delay(delay, timeProvider, ct);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "PostgreSQL no disponible (intento {Attempt}/{MaxAttempts}); se reintenta en {DelaySeconds} s")]
    private static partial void LogMigrationRetry(ILogger logger, int attempt, int maxAttempts, double delaySeconds,
        Exception ex);
}
