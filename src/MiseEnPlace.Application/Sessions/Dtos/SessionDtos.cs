using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Application.Sessions.Dtos;

public sealed record KitchenSessionDto(Guid Id, Guid RecipeId, string RecipeName, KitchenSessionStatus Status,
    DateTimeOffset TargetServeTimeUtc, DateTimeOffset PlanStartUtc, int MakespanSeconds,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? StartedAtUtc, DateTimeOffset? CompletedAtUtc,
    DateTimeOffset? CancelledAtUtc, IReadOnlyList<ScheduledStepDto> Steps);

public sealed record ScheduledStepDto(Guid StepId, string Code, string Name, KitchenStation Station,
    int DurationSeconds, int HoldingWindowSeconds, int StartOffsetSeconds,
    DateTimeOffset PlannedStartUtc, DateTimeOffset PlannedEndUtc, bool IsCritical,
    IReadOnlyList<string> PredecessorCodes, ScheduledStepStatus Status,
    DateTimeOffset? ActualStartUtc, DateTimeOffset? ActualEndUtc);
