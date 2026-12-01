using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Domain.Recipes.Exceptions;

public sealed class StepReferencedByPlatingElementException(Guid stepId, IReadOnlyList<string> elementLabels)
    : DomainException("step-referenced-by-plating",
        $"El paso no se puede eliminar: lo usan elementos del emplatado ({string.Join(", ", elementLabels)}).")
{
    public Guid StepId { get; } = stepId;

    public IReadOnlyList<string> ElementLabels { get; } = elementLabels;

    public override IReadOnlyDictionary<string, object?> Extensions => new Dictionary<string, object?>
    {
        ["stepId"] = StepId,
        ["elementLabels"] = ElementLabels,
    };
}
