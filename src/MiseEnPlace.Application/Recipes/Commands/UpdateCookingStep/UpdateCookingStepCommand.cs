using MediatR;
using MiseEnPlace.Application.Recipes.Dtos;
using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Application.Recipes.Commands.UpdateCookingStep;

public sealed record UpdateCookingStepCommand(
    Guid RecipeId,
    Guid StepId,
    string Code,
    string Name,
    KitchenStation Station,
    int DurationSeconds,
    int HoldingWindowSeconds,
    decimal? TargetTemperatureCelsius,
    string? Instructions) : IRequest<CookingStepDto>, ICookingStepFields;
