using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Domain.Recipes.Exceptions;

public sealed class DependencyCycleException(IReadOnlyList<string> cycle)
    : DomainException("dependency-cycle", $"La dependencia forma un ciclo: {string.Join(" → ", cycle)}.")
{
    /// <summary>Camino cerrado canónico de códigos (empieza y termina en el menor).</summary>
    public IReadOnlyList<string> Cycle { get; } = cycle;

    public override IReadOnlyDictionary<string, object?> Extensions =>
        new Dictionary<string, object?> { ["cycle"] = Cycle };
}
