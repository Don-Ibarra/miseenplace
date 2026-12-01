using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Domain.Recipes.Exceptions;

public sealed class SelfDependencyException(Guid stepId)
    : DomainException("self-dependency", "Un paso no puede depender de sí mismo.")
{
    public Guid StepId { get; } = stepId;

    public override IReadOnlyDictionary<string, object?> Extensions =>
        new Dictionary<string, object?> { ["stepId"] = StepId };
}
