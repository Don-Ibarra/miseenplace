using MiseEnPlace.Domain.Recipes;
using MiseEnPlace.Domain.Recipes.Exceptions;

namespace MiseEnPlace.Domain.Scheduling;

/// <summary>Listas de adyacencia con vecinos ordenados por <c>Code</c> ordinal.</summary>
internal sealed class StepGraph
{
    private readonly Dictionary<Guid, List<CookingStep>> _successors;
    private readonly Dictionary<Guid, List<CookingStep>> _predecessors;

    private StepGraph(Dictionary<Guid, List<CookingStep>> successors,
        Dictionary<Guid, List<CookingStep>> predecessors)
    {
        _successors = successors;
        _predecessors = predecessors;
    }

    public static StepGraph Build(IReadOnlyCollection<CookingStep> steps,
        IReadOnlyCollection<StepDependency> dependencies)
    {
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(dependencies);

        var byId = steps.ToDictionary(s => s.Id);
        var successors = steps.ToDictionary(s => s.Id, _ => new List<CookingStep>());
        var predecessors = steps.ToDictionary(s => s.Id, _ => new List<CookingStep>());

        foreach (var dependency in dependencies)
        {
            var predecessor = byId.GetValueOrDefault(dependency.PredecessorStepId)
                ?? throw new UnknownStepReferenceException(dependency.PredecessorStepId);
            var successor = byId.GetValueOrDefault(dependency.SuccessorStepId)
                ?? throw new UnknownStepReferenceException(dependency.SuccessorStepId);
            successors[predecessor.Id].Add(successor);
            predecessors[successor.Id].Add(predecessor);
        }

        foreach (var list in successors.Values.Concat(predecessors.Values))
        {
            list.Sort((a, b) => string.CompareOrdinal(a.Code, b.Code));
        }

        return new StepGraph(successors, predecessors);
    }

    public IReadOnlyList<CookingStep> SuccessorsOf(Guid stepId) => _successors[stepId];

    public IReadOnlyList<CookingStep> PredecessorsOf(Guid stepId) => _predecessors[stepId];
}
