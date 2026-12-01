using MiseEnPlace.Application.Recipes.Dtos;
using MiseEnPlace.Domain.Recipes;
using MiseEnPlace.Domain.Scheduling;

namespace MiseEnPlace.Application.Recipes;

public static class RecipeMappings
{
    public static RecipeSummaryDto ToSummaryDto(this Recipe recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return new RecipeSummaryDto(recipe.Id, recipe.Name, recipe.Servings, recipe.Steps.Count,
            recipe.Blueprint is not null, recipe.CreatedAtUtc, recipe.UpdatedAtUtc);
    }

    public static RecipeDetailDto ToDetailDto(this Recipe recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        var codes = recipe.StepCodesById();
        return new RecipeDetailDto(recipe.Id, recipe.Name, recipe.Description, recipe.Servings,
            [.. recipe.Steps.Select(s => s.ToDto())],
            [.. recipe.Dependencies.Select(d => d.ToDto(codes))],
            recipe.Blueprint is not null, recipe.CreatedAtUtc, recipe.UpdatedAtUtc);
    }

    public static CookingStepDto ToDto(this CookingStep step)
    {
        ArgumentNullException.ThrowIfNull(step);
        return new CookingStepDto(step.Id, step.Code, step.Name, step.Station, step.DurationSeconds,
            step.HoldingWindowSeconds, step.TargetTemperatureCelsius, step.Instructions);
    }

    public static StepDependencyDto ToDto(this StepDependency dependency, IReadOnlyDictionary<Guid, string> codesById)
    {
        ArgumentNullException.ThrowIfNull(dependency);
        ArgumentNullException.ThrowIfNull(codesById);
        return new StepDependencyDto(dependency.Id, dependency.PredecessorStepId,
            codesById[dependency.PredecessorStepId], dependency.SuccessorStepId, codesById[dependency.SuccessorStepId]);
    }

    public static ScheduleDto ToDto(this ScheduleResult schedule, Guid recipeId)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        var codes = schedule.Steps.ToDictionary(s => s.StepId, s => s.Code);
        return new ScheduleDto(recipeId, schedule.TargetServeTimeUtc, schedule.PlanStartUtc, schedule.MakespanSeconds,
            schedule.IsFeasible,
            [.. schedule.CriticalPath.Select(id => codes[id])],
            [.. schedule.Steps.Select(s => s.ToDto(codes))],
            [.. schedule.Violations.Select(v => v.ToDto())]);
    }

    public static IReadOnlyDictionary<Guid, string> StepCodesById(this Recipe recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return recipe.Steps.ToDictionary(s => s.Id, s => s.Code);
    }

    private static StepScheduleDto ToDto(this StepSchedule step, Dictionary<Guid, string> codesById) =>
        new(step.StepId, step.Code, step.Name, step.Station, step.DurationSeconds, step.HoldingWindowSeconds,
            step.EarliestStartOffsetSeconds, step.StartOffsetSeconds, step.EndOffsetSeconds, step.SlackSeconds,
            step.SecondsBeforeServe, step.IsCritical, step.PlannedStartUtc, step.PlannedEndUtc,
            [.. step.PredecessorStepIds.Select(id => codesById[id]).Order(StringComparer.Ordinal)]);

    private static ThermalViolationDto ToDto(this ThermalViolation violation) =>
        new(violation.StepCode, violation.ConsumerStepCode, violation.WaitSeconds, violation.HoldingWindowSeconds,
            violation.ExcessSeconds);
}
