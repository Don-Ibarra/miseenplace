using MiseEnPlace.Domain.Recipes;
using MiseEnPlace.Domain.Scheduling.Exceptions;

namespace MiseEnPlace.Domain.Scheduling;

/// <summary>
/// Planificación inversa ALAP: cada paso arranca lo más tarde posible sin atrasar el servicio, así las
/// ramas cortas no terminan antes y sus salidas no esperan perdiendo temperatura.
/// </summary>
public static class CriticalPathScheduler
{
    public static ScheduleResult Compute(IReadOnlyCollection<CookingStep> steps,
        IReadOnlyCollection<StepDependency> dependencies, DateTimeOffset targetServeTimeUtc)
    {
        ArgumentNullException.ThrowIfNull(steps);
        if (steps.Count == 0)
        {
            throw new EmptyRecipeGraphException();
        }

        var topological = DagValidator.EnsureAcyclic(steps, dependencies);
        var graph = StepGraph.Build(steps, dependencies);

        // Pasada hacia adelante: arranque y fin más tempranos (ES/EF).
        var earliestStart = new Dictionary<Guid, int>();
        var earliestFinish = new Dictionary<Guid, int>();
        foreach (var step in topological)
        {
            var es = graph.PredecessorsOf(step.Id).Select(p => earliestFinish[p.Id]).DefaultIfEmpty(0).Max();
            earliestStart[step.Id] = es;
            earliestFinish[step.Id] = es + step.DurationSeconds;
        }

        var makespan = earliestFinish.Values.Max();
        var planStart = targetServeTimeUtc.AddSeconds(-makespan);

        // Pasada hacia atrás: arranque y fin más tardíos (LS/LF) sin atrasar T.
        var latestStart = new Dictionary<Guid, int>();
        var latestFinish = new Dictionary<Guid, int>();
        foreach (var step in topological.Reverse())
        {
            var lf = graph.SuccessorsOf(step.Id).Select(s => latestStart[s.Id]).DefaultIfEmpty(makespan).Min();
            latestFinish[step.Id] = lf;
            latestStart[step.Id] = lf - step.DurationSeconds;
        }

        var schedules = steps
            .Select(step =>
            {
                var slack = latestStart[step.Id] - earliestStart[step.Id];
                return new StepSchedule(
                    step.Id, step.Code, step.Name, step.Station, step.DurationSeconds, step.HoldingWindowSeconds,
                    EarliestStartOffsetSeconds: earliestStart[step.Id],
                    StartOffsetSeconds: latestStart[step.Id],
                    EndOffsetSeconds: latestFinish[step.Id],
                    SlackSeconds: slack,
                    SecondsBeforeServe: makespan - latestStart[step.Id],
                    IsCritical: slack == 0,
                    PlannedStartUtc: planStart.AddSeconds(latestStart[step.Id]),
                    PlannedEndUtc: planStart.AddSeconds(latestFinish[step.Id]),
                    PredecessorStepIds: graph.PredecessorsOf(step.Id).Select(p => p.Id).ToList());
            })
            .OrderBy(s => s.StartOffsetSeconds)
            .ThenBy(s => s.Code, StringComparer.Ordinal)
            .ToList();

        var criticalPath = FindCriticalPath(topological, graph, earliestStart, earliestFinish, latestStart);
        var violations = FindThermalViolations(topological, graph, latestStart, latestFinish);

        return new ScheduleResult(targetServeTimeUtc, planStart, makespan, schedules, criticalPath, violations);
    }

    private static List<Guid> FindCriticalPath(IReadOnlyList<CookingStep> steps, StepGraph graph,
        Dictionary<Guid, int> earliestStart, Dictionary<Guid, int> earliestFinish, Dictionary<Guid, int> latestStart)
    {
        bool IsCritical(CookingStep s) => latestStart[s.Id] == earliestStart[s.Id];

        var current = steps
            .Where(s => graph.PredecessorsOf(s.Id).Count == 0 && IsCritical(s))
            .OrderBy(s => s.Code, StringComparer.Ordinal)
            .First();
        var path = new List<Guid> { current.Id };

        // Siempre existe un sucesor crítico contiguo: el que fija LF del paso actual.
        while (graph.SuccessorsOf(current.Id).Count > 0)
        {
            var finish = earliestFinish[current.Id];
            current = graph.SuccessorsOf(current.Id).First(s => IsCritical(s) && earliestStart[s.Id] == finish);
            path.Add(current.Id);
        }

        return path;
    }

    /// <summary>
    /// En una bifurcación, la salida queda lista para el primer consumidor y espera al resto: si esa espera
    /// supera la ventana térmica, ningún horario único del paso sirve.
    /// </summary>
    private static List<ThermalViolation> FindThermalViolations(IReadOnlyList<CookingStep> steps, StepGraph graph,
        Dictionary<Guid, int> latestStart, Dictionary<Guid, int> latestFinish)
    {
        var violations = new List<ThermalViolation>();
        foreach (var step in steps.OrderBy(s => s.Code, StringComparer.Ordinal))
        {
            foreach (var consumer in graph.SuccessorsOf(step.Id))
            {
                var wait = latestStart[consumer.Id] - latestFinish[step.Id];
                if (wait > step.HoldingWindowSeconds)
                {
                    violations.Add(new ThermalViolation(step.Id, step.Code, consumer.Id, consumer.Code,
                        wait, step.HoldingWindowSeconds, wait - step.HoldingWindowSeconds));
                }
            }
        }

        return violations;
    }
}
