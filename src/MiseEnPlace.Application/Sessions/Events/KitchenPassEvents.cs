using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Application.Sessions.Events;

public sealed record SessionStartedEvent(Guid SessionId, Guid RecipeId, string RecipeName, DateTimeOffset StartedAtUtc,
    DateTimeOffset PlanStartUtc, DateTimeOffset TargetServeTimeUtc);

public sealed record StepUpcomingEvent(Guid SessionId, Guid StepId, string StepCode, string StepName,
    KitchenStation Station, DateTimeOffset PlannedStartUtc, int SecondsUntilStart);

public sealed record StepDueEvent(Guid SessionId, Guid StepId, string StepCode, string StepName,
    KitchenStation Station, DateTimeOffset PlannedStartUtc, bool IsCritical, IReadOnlyList<string> BlockedByStepCodes);

public sealed record StepStartedEvent(Guid SessionId, Guid StepId, string StepCode, KitchenStation Station,
    DateTimeOffset ActualStartUtc, int DeviationSeconds);

public sealed record StepCompletedEvent(Guid SessionId, Guid StepId, string StepCode, KitchenStation Station,
    DateTimeOffset ActualEndUtc, IReadOnlyList<string> UnblockedStepCodes);

/// <param name="StepId">Sucesor que quedó listo para arrancar.</param>
public sealed record DependencyResolvedEvent(Guid SessionId, Guid StepId, string StepCode, KitchenStation Station,
    string ResolvedByStepCode, DateTimeOffset PlannedStartUtc);

public sealed record CriticalStepDelayedEvent(Guid SessionId, Guid StepId, string StepCode, KitchenStation Station,
    DateTimeOffset PlannedStartUtc, int DelaySeconds, DateTimeOffset ProjectedServeTimeUtc);

public sealed record HoldingWindowExceededEvent(Guid SessionId, Guid StepId, string StepCode, KitchenStation Station,
    DateTimeOffset CompletedAtUtc, int HoldingWindowSeconds, int ExceededBySeconds,
    IReadOnlyList<string> PendingConsumerStepCodes);

public sealed record SessionCompletedEvent(Guid SessionId, DateTimeOffset CompletedAtUtc,
    DateTimeOffset TargetServeTimeUtc, int ServeDeviationSeconds);

public sealed record SessionCancelledEvent(Guid SessionId, DateTimeOffset CancelledAtUtc);
