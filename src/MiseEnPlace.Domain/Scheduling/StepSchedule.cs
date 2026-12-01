using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Domain.Scheduling;

/// <summary>Offsets en segundos relativos a <c>PlanStartUtc</c> (T0).</summary>
public sealed record StepSchedule(
    Guid StepId,
    string Code,
    string Name,
    KitchenStation Station,
    int DurationSeconds,
    int HoldingWindowSeconds,
    int EarliestStartOffsetSeconds,
    int StartOffsetSeconds,
    int EndOffsetSeconds,
    int SlackSeconds,
    int SecondsBeforeServe,
    bool IsCritical,
    DateTimeOffset PlannedStartUtc,
    DateTimeOffset PlannedEndUtc,
    IReadOnlyList<Guid> PredecessorStepIds);
