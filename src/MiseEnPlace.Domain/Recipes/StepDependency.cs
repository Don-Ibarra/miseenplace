using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Domain.Recipes;

/// <summary>Arista <c>predecesor → sucesor</c>: el sucesor consume la salida del predecesor.</summary>
public sealed class StepDependency : Entity
{
    internal StepDependency(Guid recipeId, Guid predecessorStepId, Guid successorStepId)
    {
        RecipeId = recipeId;
        PredecessorStepId = predecessorStepId;
        SuccessorStepId = successorStepId;
    }

    public Guid RecipeId { get; private set; }

    public Guid PredecessorStepId { get; private set; }

    public Guid SuccessorStepId { get; private set; }
}
