using MiseEnPlace.Application.Plating.Dtos;
using MiseEnPlace.Domain.Plating;

namespace MiseEnPlace.Application.Plating;

public static class PlatingMappings
{
    public const string CoordinateSystem = "origin=plate-center;units=mm;x=right;y=away-from-diner;z=layer-ascending";

    /// <param name="stepCodesById">Códigos de los pasos de la receta dueña del plano.</param>
    public static PlatingBlueprintDto ToDto(this PlatingBlueprint blueprint,
        IReadOnlyDictionary<Guid, string> stepCodesById)
    {
        ArgumentNullException.ThrowIfNull(blueprint);
        ArgumentNullException.ThrowIfNull(stepCodesById);
        return new PlatingBlueprintDto(blueprint.Id, blueprint.RecipeId, blueprint.PlateShape,
            blueprint.PlateDiameterMm, blueprint.Notes, CoordinateSystem,
            [.. blueprint.Elements.Select(e => e.ToDto(stepCodesById))],
            blueprint.UpdatedAtUtc);
    }

    private static PlatingElementDto ToDto(this PlatingElement element,
        IReadOnlyDictionary<Guid, string> stepCodesById) =>
        new(element.Id, element.SourceStepId, stepCodesById[element.SourceStepId], element.Label,
            element.Position.XMm, element.Position.YMm, element.Layer, element.WeightGrams, element.FootprintMm,
            element.Shape, element.RotationDegrees, element.Tool, element.SortOrder);
}
