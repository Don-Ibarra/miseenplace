using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Presentation.Contracts;

public sealed record PlatingBlueprintRequest(
    PlateShape PlateShape,
    int PlateDiameterMm,
    string? Notes,
    IReadOnlyList<PlatingElementRequest> Elements);

public sealed record PlatingElementRequest(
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
