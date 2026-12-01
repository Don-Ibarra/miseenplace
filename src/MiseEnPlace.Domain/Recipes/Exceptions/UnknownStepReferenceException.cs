using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Domain.Recipes.Exceptions;

public sealed class UnknownStepReferenceException(Guid stepId)
    : DomainException("unknown-step-reference", $"El paso '{stepId}' no pertenece a la receta o a la sesión.")
{
    public Guid StepId { get; } = stepId;

    public override IReadOnlyDictionary<string, object?> Extensions =>
        new Dictionary<string, object?> { ["stepId"] = StepId };
}
