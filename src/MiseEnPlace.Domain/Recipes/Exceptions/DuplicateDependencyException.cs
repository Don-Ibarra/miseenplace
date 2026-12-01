using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Domain.Recipes.Exceptions;

public sealed class DuplicateDependencyException(Guid predecessorStepId, Guid successorStepId)
    : DomainException("duplicate-dependency", "La dependencia entre esos dos pasos ya existe.")
{
    public Guid PredecessorStepId { get; } = predecessorStepId;

    public Guid SuccessorStepId { get; } = successorStepId;

    public override IReadOnlyDictionary<string, object?> Extensions => new Dictionary<string, object?>
    {
        ["predecessorStepId"] = PredecessorStepId,
        ["successorStepId"] = SuccessorStepId,
    };
}
