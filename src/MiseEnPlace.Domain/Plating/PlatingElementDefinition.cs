using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Domain.Plating;

public sealed record PlatingElementDefinition(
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
