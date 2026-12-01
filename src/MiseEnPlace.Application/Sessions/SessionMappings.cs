using MiseEnPlace.Application.Sessions.Dtos;
using MiseEnPlace.Domain.Sessions;

namespace MiseEnPlace.Application.Sessions;

public static class SessionMappings
{
    public static KitchenSessionDto ToDto(this KitchenSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return new KitchenSessionDto(session.Id, session.RecipeId, session.RecipeName, session.Status,
            session.TargetServeTimeUtc, session.PlanStartUtc, session.MakespanSeconds, session.CreatedAtUtc,
            session.StartedAtUtc, session.CompletedAtUtc, session.CancelledAtUtc,
            [.. session.Steps
                .OrderBy(s => s.PlannedStartUtc)
                .ThenBy(s => s.Code, StringComparer.Ordinal)
                .Select(session.ToStepDto)]);
    }

    /// <summary>Los predecesores se guardan por Id; los códigos salen de la misma sesión.</summary>
    public static ScheduledStepDto ToStepDto(this KitchenSession session, ScheduledStep step)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(step);
        var predecessorCodes = session.Steps
            .Where(s => step.PredecessorStepIds.Contains(s.StepId))
            .Select(s => s.Code)
            .Order(StringComparer.Ordinal)
            .ToList();
        return new ScheduledStepDto(step.StepId, step.Code, step.Name, step.Station, step.DurationSeconds,
            step.HoldingWindowSeconds, step.StartOffsetSeconds, step.PlannedStartUtc, step.PlannedEndUtc,
            step.IsCritical, predecessorCodes, step.Status, step.ActualStartUtc, step.ActualEndUtc);
    }
}
