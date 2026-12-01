using MediatR;
using MiseEnPlace.Application.Plating.Dtos;
using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Application.Plating.Commands.UpsertPlatingBlueprint;

public sealed record UpsertPlatingBlueprintCommand(
    Guid RecipeId,
    PlateShape PlateShape,
    int PlateDiameterMm,
    string? Notes,
    IReadOnlyList<PlatingElementInput> Elements) : IRequest<PlatingBlueprintDto>;

public sealed record PlatingElementInput(
    Guid SourceStepId,
    string Label,
    decimal XMm,
    decimal YMm,
    int Layer,
    decimal WeightGrams,
    decimal FootprintMm,
    ElementShape Shape,
    int RotationDegrees,
    PlatingTool Tool);
