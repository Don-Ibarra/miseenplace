namespace MiseEnPlace.Domain.Scheduling;

public sealed record ScheduleResult(
    DateTimeOffset TargetServeTimeUtc,
    DateTimeOffset PlanStartUtc,
    int MakespanSeconds,
    IReadOnlyList<StepSchedule> Steps,
    IReadOnlyList<Guid> CriticalPath,
    IReadOnlyList<ThermalViolation> Violations)
{
    public bool IsFeasible => Violations.Count == 0;
}
