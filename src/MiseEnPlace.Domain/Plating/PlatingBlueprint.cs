using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Domain.Plating;

/// <summary>Plano de emplatado: origen en el centro del plato, milímetros, <c>Layer</c> mayor = más arriba.</summary>
public sealed class PlatingBlueprint : Entity
{
    private readonly List<PlatingElement> _elements = [];

    // Para EF Core: materializa desde la base sin pasar por las validaciones del plano.
    private PlatingBlueprint()
    {
    }

    internal PlatingBlueprint(Guid recipeId, PlateShape plateShape, int plateDiameterMm, string? notes,
        IReadOnlyList<PlatingElementDefinition> elements, DateTimeOffset nowUtc)
    {
        RecipeId = recipeId;
        Replace(plateShape, plateDiameterMm, notes, elements, nowUtc);
    }

    public Guid RecipeId { get; private set; }

    public PlateShape PlateShape { get; private set; }

    /// <summary>Diámetro del plato redondo o lado del cuadrado.</summary>
    public int PlateDiameterMm { get; private set; }

    public string? Notes { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public IReadOnlyCollection<PlatingElement> Elements =>
        _elements.OrderBy(e => e.Layer).ThenBy(e => e.SortOrder).ToList().AsReadOnly();

    /// <summary>Valida todo el plano nuevo antes de reemplazar el anterior.</summary>
    internal void Replace(PlateShape plateShape, int plateDiameterMm, string? notes,
        IReadOnlyList<PlatingElementDefinition> elements, DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(elements);

        var shape = Guard.AgainstUndefinedEnum(plateShape, nameof(PlateShape));
        var diameter = Guard.AgainstOutOfRange(plateDiameterMm, DomainLimits.PlateDiameterMinMm,
            DomainLimits.PlateDiameterMaxMm, nameof(PlateDiameterMm));
        var validNotes = Guard.AgainstTooLong(notes, nameof(Notes), DomainLimits.BlueprintNotesMaxLength);

        var newElements = elements.Select((definition, index) => new PlatingElement(Id, definition, index)).ToList();
        var outside = newElements.Find(e => !e.FitsOn(shape, diameter));
        if (outside is not null)
        {
            throw new ElementOutsidePlateException(outside.Label, outside.Position.XMm, outside.Position.YMm,
                outside.FootprintMm, diameter);
        }

        PlateShape = shape;
        PlateDiameterMm = diameter;
        Notes = validNotes;
        UpdatedAtUtc = nowUtc;
        _elements.Clear();
        _elements.AddRange(newElements);
    }
}
