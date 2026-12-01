using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Application.Recipes.Dtos;

public sealed record RecipeSummaryDto(Guid Id, string Name, int Servings, int StepCount, bool HasBlueprint,
    DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc);

public sealed record RecipeDetailDto(Guid Id, string Name, string? Description, int Servings,
    IReadOnlyList<CookingStepDto> Steps, IReadOnlyList<StepDependencyDto> Dependencies, bool HasBlueprint,
    DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc);

public sealed record CookingStepDto(Guid Id, string Code, string Name, KitchenStation Station,
    int DurationSeconds, int HoldingWindowSeconds, decimal? TargetTemperatureCelsius, string? Instructions);

public sealed record StepDependencyDto(Guid Id, Guid PredecessorStepId, string PredecessorCode,
    Guid SuccessorStepId, string SuccessorCode);
