using MiseEnPlace.Domain.Recipes;
using MiseEnPlace.Domain.Recipes.Exceptions;

namespace MiseEnPlace.Domain.Scheduling;

/// <summary>
/// Validación del grafo de pasos. Todo desempate se hace por <c>Code</c> ordinal para que el orden
/// topológico y los ciclos informados sean los mismos en cada ejecución.
/// </summary>
public static class DagValidator
{
    private static readonly Comparer<CookingStep> _byCode = Comparer<CookingStep>.Create((a, b) =>
    {
        var byCode = string.CompareOrdinal(a.Code, b.Code);
        return byCode != 0 ? byCode : a.Id.CompareTo(b.Id);
    });

    /// <summary>
    /// BFS desde <paramref name="fromStepId"/> siguiendo sucesores. Devuelve el camino
    /// <c>[from, …, to]</c> o <c>null</c> si <paramref name="toStepId"/> no es alcanzable.
    /// </summary>
    public static IReadOnlyList<Guid>? FindPathOrNull(IReadOnlyCollection<CookingStep> steps,
        IReadOnlyCollection<StepDependency> dependencies, Guid fromStepId, Guid toStepId)
    {
        var graph = StepGraph.Build(steps, dependencies);
        var parent = new Dictionary<Guid, Guid> { [fromStepId] = fromStepId };
        var queue = new Queue<Guid>([fromStepId]);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current == toStepId)
            {
                var path = new List<Guid> { current };
                while (current != fromStepId)
                {
                    current = parent[current];
                    path.Add(current);
                }

                path.Reverse();
                return path;
            }

            foreach (var next in graph.SuccessorsOf(current))
            {
                if (parent.TryAdd(next.Id, current))
                {
                    queue.Enqueue(next.Id);
                }
            }
        }

        return null;
    }

    /// <summary>Kahn con cola ordenada por <c>Code</c>: devuelve un orden topológico determinístico.</summary>
    public static IReadOnlyList<CookingStep> EnsureAcyclic(IReadOnlyCollection<CookingStep> steps,
        IReadOnlyCollection<StepDependency> dependencies)
    {
        var graph = StepGraph.Build(steps, dependencies);
        var inDegree = steps.ToDictionary(s => s.Id, s => graph.PredecessorsOf(s.Id).Count);
        var ready = new SortedSet<CookingStep>(steps.Where(s => inDegree[s.Id] == 0), _byCode);
        var order = new List<CookingStep>(steps.Count);

        while (ready.Count > 0)
        {
            var step = ready.Min!;
            ready.Remove(step);
            order.Add(step);
            foreach (var successor in graph.SuccessorsOf(step.Id))
            {
                if (--inDegree[successor.Id] == 0)
                {
                    ready.Add(successor);
                }
            }
        }

        if (order.Count < steps.Count)
        {
            throw new DependencyCycleException(Canonicalize(FindCycle(steps, order, graph)));
        }

        return order;
    }

    /// <summary>Rota el camino cerrado <c>[c0, …, ck = c0]</c> para que empiece y termine en el menor código.</summary>
    public static IReadOnlyList<string> Canonicalize(IReadOnlyList<string> cycle)
    {
        ArgumentNullException.ThrowIfNull(cycle);
        if (cycle.Count < 2)
        {
            return [.. cycle];
        }

        var open = cycle.Take(cycle.Count - 1).ToList();
        var start = 0;
        for (var i = 1; i < open.Count; i++)
        {
            if (string.CompareOrdinal(open[i], open[start]) < 0)
            {
                start = i;
            }
        }

        var rotated = open.Skip(start).Concat(open.Take(start)).ToList();
        rotated.Add(rotated[0]);
        return rotated;
    }

    /// <summary>
    /// Los nodos que Kahn no pudo ordenar tienen todos un predecesor entre ellos: caminando hacia atrás
    /// por el predecesor de menor código se repite un nodo, y ese tramo es un ciclo.
    /// </summary>
    private static List<string> FindCycle(IReadOnlyCollection<CookingStep> steps, List<CookingStep> order,
        StepGraph graph)
    {
        var sorted = order.Select(s => s.Id).ToHashSet();
        var remaining = steps.Where(s => !sorted.Contains(s.Id)).ToHashSet();
        var current = remaining.Min(_byCode)!;
        var walk = new List<CookingStep>();
        var firstSeenAt = new Dictionary<Guid, int>();

        while (firstSeenAt.TryAdd(current.Id, walk.Count))
        {
            walk.Add(current);
            current = graph.PredecessorsOf(current.Id).Where(remaining.Contains).Min(_byCode)!;
        }

        var backwards = walk.Skip(firstSeenAt[current.Id]).Select(s => s.Code).ToList();
        backwards.Add(current.Code);
        backwards.Reverse();
        return backwards;
    }
}
