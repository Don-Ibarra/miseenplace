namespace MiseEnPlace.Domain.Plating;

/// <summary>Milímetros desde el centro del plato: X hacia la derecha del comensal, Y hacia las 12 en punto.</summary>
public readonly record struct PlatePosition(decimal XMm, decimal YMm);
