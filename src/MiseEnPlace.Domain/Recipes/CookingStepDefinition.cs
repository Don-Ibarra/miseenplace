using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Domain.Recipes;

public sealed record CookingStepDefinition(
    string Code,
    string Name,
    KitchenStation Station,
    int DurationSeconds,
    int HoldingWindowSeconds,
    decimal? TargetTemperatureCelsius,
    string? Instructions);
