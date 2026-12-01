using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Application.Recipes.Dtos;

public sealed record ScheduleDto(Guid RecipeId, DateTimeOffset TargetServeTimeUtc, DateTimeOffset PlanStartUtc,
    int MakespanSeconds, bool IsFeasible, IReadOnlyList<string> CriticalPath,
    IReadOnlyList<StepScheduleDto> Steps, IReadOnlyList<ThermalViolationDto> Violations);

public sealed record StepScheduleDto(Guid StepId, string Code, string Name, KitchenStation Station,
    int DurationSeconds, int HoldingWindowSeconds, int EarliestStartOffsetSeconds, int StartOffsetSeconds,
    int EndOffsetSeconds, int SlackSeconds, int SecondsBeforeServe, bool IsCritical,
    DateTimeOffset PlannedStartUtc, DateTimeOffset PlannedEndUtc, IReadOnlyList<string> PredecessorCodes);

public sealed record ThermalViolationDto(string StepCode, string ConsumerStepCode,
    int WaitSeconds, int HoldingWindowSeconds, int ExcessSeconds);
