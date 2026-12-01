using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Presentation.Contracts;

/// <summary>Body de alta (#3) y de modificación (#5) de una receta.</summary>
public sealed record RecipeRequest(string Name, string? Description, int Servings);

/// <summary>Body de alta (#7) y de modificación (#8) de un paso.</summary>
public sealed record CookingStepRequest(
    string Code,
    string Name,
    KitchenStation Station,
    int DurationSeconds,
    int HoldingWindowSeconds,
    decimal? TargetTemperatureCelsius,
    string? Instructions);

public sealed record StepDependencyRequest(Guid PredecessorStepId, Guid SuccessorStepId);
