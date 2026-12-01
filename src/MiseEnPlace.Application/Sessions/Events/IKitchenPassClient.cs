namespace MiseEnPlace.Application.Sessions.Events;

/// <summary>Cliente tipado del hub: cada método es el nombre del evento que recibe el JS.</summary>
public interface IKitchenPassClient
{
    Task SessionStarted(SessionStartedEvent e);

    Task StepUpcoming(StepUpcomingEvent e);

    Task StepDue(StepDueEvent e);

    Task StepStarted(StepStartedEvent e);

    Task StepCompleted(StepCompletedEvent e);

    Task DependencyResolved(DependencyResolvedEvent e);

    Task CriticalStepDelayed(CriticalStepDelayedEvent e);

    Task HoldingWindowExceeded(HoldingWindowExceededEvent e);

    Task SessionCompleted(SessionCompletedEvent e);

    Task SessionCancelled(SessionCancelledEvent e);
}
