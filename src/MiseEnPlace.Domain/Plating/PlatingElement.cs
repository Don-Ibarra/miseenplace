using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Domain.Plating;

public sealed class PlatingElement : Entity
{
    // Para EF Core: materializa desde la base sin pasar por las validaciones de la definición.
    private PlatingElement()
    {
        Label = string.Empty;
    }

    internal PlatingElement(Guid blueprintId, PlatingElementDefinition definition, int sortOrder)
    {
        ArgumentNullException.ThrowIfNull(definition);

        BlueprintId = blueprintId;
        SourceStepId = definition.SourceStepId;
        Label = Guard.AgainstNullOrWhiteSpace(definition.Label, nameof(Label), DomainLimits.ElementLabelMaxLength);
        Position = new PlatePosition(
            Guard.AgainstOutOfRange(definition.XMm, DomainLimits.CoordinateMinMm, DomainLimits.CoordinateMaxMm,
                nameof(PlatePosition.XMm)),
            Guard.AgainstOutOfRange(definition.YMm, DomainLimits.CoordinateMinMm, DomainLimits.CoordinateMaxMm,
                nameof(PlatePosition.YMm)));
        Layer = Guard.AgainstOutOfRange(definition.Layer, DomainLimits.LayerMin, DomainLimits.LayerMax, nameof(Layer));
        WeightGrams = Guard.AgainstOutOfRange(definition.WeightGrams, DomainLimits.WeightGramsMin,
            DomainLimits.WeightGramsMax, nameof(WeightGrams));
        FootprintMm = Guard.AgainstOutOfRange(definition.FootprintMm, DomainLimits.FootprintMinMm,
            DomainLimits.FootprintMaxMm, nameof(FootprintMm));
        Shape = Guard.AgainstUndefinedEnum(definition.Shape, nameof(Shape));
        RotationDegrees = Guard.AgainstOutOfRange(definition.RotationDegrees, DomainLimits.RotationMinDegrees,
            DomainLimits.RotationMaxDegrees, nameof(RotationDegrees));
        Tool = Guard.AgainstUndefinedEnum(definition.Tool, nameof(Tool));
        SortOrder = sortOrder;
    }

    public Guid BlueprintId { get; private set; }

    /// <summary>Paso de la misma receta que produce el componente.</summary>
    public Guid SourceStepId { get; private set; }

    public string Label { get; private set; }

    public PlatePosition Position { get; private set; }

    /// <summary>Altura en el montaje: mayor = más arriba.</summary>
    public int Layer { get; private set; }

    public decimal WeightGrams { get; private set; }

    /// <summary>Diámetro del área que ocupa el elemento sobre el plato.</summary>
    public decimal FootprintMm { get; private set; }

    public ElementShape Shape { get; private set; }

    public int RotationDegrees { get; private set; }

    public PlatingTool Tool { get; private set; }

    public int SortOrder { get; private set; }

    /// <summary>
    /// Se compara con cuadrados en <c>decimal</c> para no perder exactitud con una raíz en <c>double</c>:
    /// un elemento apoyado justo en el borde tiene que seguir siendo válido.
    /// </summary>
    internal bool FitsOn(PlateShape shape, int plateDiameterMm)
    {
        var r = FootprintMm / 2m;
        var plateRadius = plateDiameterMm / 2m;
        var x = Position.XMm;
        var y = Position.YMm;

        if (shape == PlateShape.Square)
        {
            return Math.Abs(x) + r <= plateRadius && Math.Abs(y) + r <= plateRadius;
        }

        var room = plateRadius - r;
        return room >= 0m && (x * x) + (y * y) <= room * room;
    }
}
