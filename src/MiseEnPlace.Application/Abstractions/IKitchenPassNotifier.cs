using MiseEnPlace.Application.Sessions.Events;

namespace MiseEnPlace.Application.Abstractions;

public interface IKitchenPassNotifier
{
    Task SessionStartedAsync(SessionStartedEvent e, CancellationToken ct);

    Task StepUpcomingAsync(StepUpcomingEvent e, CancellationToken ct);

    Task StepDueAsync(StepDueEvent e, CancellationToken ct);

    Task StepStartedAsync(StepStartedEvent e, CancellationToken ct);

    Task StepCompletedAsync(StepCompletedEvent e, CancellationToken ct);

    Task DependencyResolvedAsync(DependencyResolvedEvent e, CancellationToken ct);

    Task CriticalStepDelayedAsync(CriticalStepDelayedEvent e, CancellationToken ct);

    Task HoldingWindowExceededAsync(HoldingWindowExceededEvent e, CancellationToken ct);

    Task SessionCompletedAsync(SessionCompletedEvent e, CancellationToken ct);

    Task SessionCancelledAsync(SessionCancelledEvent e, CancellationToken ct);
}
