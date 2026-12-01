using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Application.Plating.Dtos;

public sealed record PlatingBlueprintDto(Guid Id, Guid RecipeId, PlateShape PlateShape, int PlateDiameterMm,
    string? Notes, string CoordinateSystem, IReadOnlyList<PlatingElementDto> Elements, DateTimeOffset UpdatedAtUtc);

public sealed record PlatingElementDto(Guid Id, Guid SourceStepId, string SourceStepCode, string Label,
    decimal XMm, decimal YMm, int Layer, decimal WeightGrams, decimal FootprintMm,
    ElementShape Shape, int RotationDegrees, PlatingTool Tool, int SortOrder);
