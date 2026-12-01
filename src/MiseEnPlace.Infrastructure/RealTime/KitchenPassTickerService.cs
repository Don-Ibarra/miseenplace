using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MiseEnPlace.Application.Common.Options;
using MiseEnPlace.Application.Sessions.Commands.DispatchKitchenAlerts;

namespace MiseEnPlace.Infrastructure.RealTime;

/// <summary>Despacha las alertas por tiempo del Modo Pase (ADR-004): qué alertar lo decide el dominio.</summary>
public sealed partial class KitchenPassTickerService(
    IServiceScopeFactory scopeFactory,
    IOptions<KitchenPassOptions> options,
    TimeProvider timeProvider,
    ILogger<KitchenPassTickerService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(
            TimeSpan.FromMilliseconds(options.Value.TickIntervalMilliseconds), timeProvider);

        while (await WaitForNextTickAsync(timer, stoppingToken))
        {
            try
            {
                // Un scope por tick: el DbContext no se comparte entre ticks ni acumula entidades rastreadas.
                await using var scope = scopeFactory.CreateAsyncScope();
                var sender = scope.ServiceProvider.GetRequiredService<ISender>();
                await sender.Send(new DispatchKitchenAlertsCommand(), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
#pragma warning disable CA1031 // Un tick fallido (p. ej. la base caída un instante) no debe matar el ticker.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                LogTickFailed(logger, ex);
            }
        }
    }

    private static async Task<bool> WaitForNextTickAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Falló el tick de alertas del Modo Pase; se reintenta en el próximo")]
    private static partial void LogTickFailed(ILogger logger, Exception ex);
}
