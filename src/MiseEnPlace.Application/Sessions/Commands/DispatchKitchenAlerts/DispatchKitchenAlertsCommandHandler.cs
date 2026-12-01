using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Application.Common.Options;
using MiseEnPlace.Application.Sessions.Events;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Sessions;

namespace MiseEnPlace.Application.Sessions.Commands.DispatchKitchenAlerts;

/// <remarks>Proceso interno: recorre las sesiones de todos los chefs, por eso no usa <c>ICurrentUser</c>.</remarks>
public sealed partial class DispatchKitchenAlertsCommandHandler(
    IKitchenSessionRepository sessions,
    IUnitOfWork unitOfWork,
    IKitchenPassNotifier notifier,
    TimeProvider timeProvider,
    IOptions<KitchenPassOptions> options,
    ILogger<DispatchKitchenAlertsCommandHandler> logger)
    : IRequestHandler<DispatchKitchenAlertsCommand, int>
{
    public async Task<int> Handle(DispatchKitchenAlertsCommand request, CancellationToken cancellationToken)
    {
        var settings = options.Value.ToAlertSettings();
        var now = timeProvider.GetUtcNow();
        var emitted = 0;

        foreach (var session in await sessions.ListRunningAsync(cancellationToken))
        {
            var alerts = session.CollectDueAlerts(now, settings);
            if (alerts.Count == 0)
            {
                continue;
            }

            // Se guarda por sesión: las marcas *NotifiedAtUtc evitan repetir alertas, y un conflicto en una
            // sesión no debe frenar las demás. Esas alertas se vuelven a calcular en el próximo tick.
            try
            {
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }
            catch (ConcurrencyConflictException ex)
            {
                LogConcurrencyConflict(logger, session.Id, ex);
                continue;
            }

            foreach (var alert in alerts)
            {
                await SafeNotification.SendAsync(logger, alert.Type.ToString(), session.Id,
                    () => NotifyAsync(session, alert, cancellationToken));
            }

            emitted += alerts.Count;
        }

        return emitted;
    }

    private Task NotifyAsync(KitchenSession session, KitchenAlert alert, CancellationToken ct)
    {
        var step = session.Steps.Single(s => s.StepId == alert.StepId);
        return alert.Type switch
        {
            KitchenAlertType.StepUpcoming => notifier.StepUpcomingAsync(
                new StepUpcomingEvent(session.Id, alert.StepId, alert.StepCode, alert.StepName, alert.Station,
                    alert.PlannedStartUtc, alert.Seconds), ct),
            KitchenAlertType.StepDue => notifier.StepDueAsync(
                new StepDueEvent(session.Id, alert.StepId, alert.StepCode, alert.StepName, alert.Station,
                    alert.PlannedStartUtc, step.IsCritical, alert.RelatedStepCodes), ct),
            KitchenAlertType.CriticalStepDelayed => notifier.CriticalStepDelayedAsync(
                new CriticalStepDelayedEvent(session.Id, alert.StepId, alert.StepCode, alert.Station,
                    alert.PlannedStartUtc, alert.Seconds, session.TargetServeTimeUtc.AddSeconds(alert.Seconds)), ct),
            KitchenAlertType.HoldingWindowExceeded => notifier.HoldingWindowExceededAsync(
                new HoldingWindowExceededEvent(session.Id, alert.StepId, alert.StepCode, alert.Station,
                    step.ActualEndUtc!.Value, step.HoldingWindowSeconds, alert.Seconds, alert.RelatedStepCodes), ct),
            _ => throw new ArgumentOutOfRangeException(nameof(alert), alert.Type, "Tipo de alerta desconocido."),
        };
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Conflicto de concurrencia al despachar alertas de la sesión {SessionId}; se reintenta en el próximo tick")]
    private static partial void LogConcurrencyConflict(ILogger logger, Guid sessionId, Exception ex);
}
