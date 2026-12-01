using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Scheduling;

namespace MiseEnPlace.Domain.Sessions;

/// <summary>Copia congelada de un <see cref="StepSchedule"/> más su avance real durante el servicio.</summary>
public sealed class ScheduledStep : Entity
{
    // Para EF Core: materializa desde la base sin un StepSchedule de origen.
    private ScheduledStep()
    {
        Code = string.Empty;
        Name = string.Empty;
        PredecessorStepIds = [];
    }

    internal ScheduledStep(Guid sessionId, StepSchedule schedule)
    {
        SessionId = sessionId;
        StepId = schedule.StepId;
        Code = schedule.Code;
        Name = schedule.Name;
        Station = schedule.Station;
        DurationSeconds = schedule.DurationSeconds;
        HoldingWindowSeconds = schedule.HoldingWindowSeconds;
        StartOffsetSeconds = schedule.StartOffsetSeconds;
        PlannedStartUtc = schedule.PlannedStartUtc;
        PlannedEndUtc = schedule.PlannedEndUtc;
        IsCritical = schedule.IsCritical;
        PredecessorStepIds = [.. schedule.PredecessorStepIds];
        Status = ScheduledStepStatus.Pending;
    }

    public Guid SessionId { get; private set; }

    /// <summary>Id del <c>CookingStep</c> original de la receta.</summary>
    public Guid StepId { get; private set; }

    public string Code { get; private set; }

    public string Name { get; private set; }

    public KitchenStation Station { get; private set; }

    public int DurationSeconds { get; private set; }

    public int HoldingWindowSeconds { get; private set; }

    public int StartOffsetSeconds { get; private set; }

    public DateTimeOffset PlannedStartUtc { get; private set; }

    public DateTimeOffset PlannedEndUtc { get; private set; }

    public bool IsCritical { get; private set; }

    /// <summary><c>List</c> y no una interfaz: se mapea a una columna <c>uuid[]</c>.</summary>
    public List<Guid> PredecessorStepIds { get; private set; }

    public ScheduledStepStatus Status { get; private set; }

    public DateTimeOffset? ActualStartUtc { get; private set; }

    public DateTimeOffset? ActualEndUtc { get; private set; }

    public DateTimeOffset? UpcomingNotifiedAtUtc { get; internal set; }

    public DateTimeOffset? DueNotifiedAtUtc { get; internal set; }

    public DateTimeOffset? DelayNotifiedAtUtc { get; internal set; }

    public DateTimeOffset? HoldingExceededNotifiedAtUtc { get; internal set; }

    internal void MarkStarted(DateTimeOffset nowUtc)
    {
        Status = ScheduledStepStatus.InProgress;
        ActualStartUtc = nowUtc;
        // Avisar "le toca" a algo que ya arrancó no aporta nada.
        DueNotifiedAtUtc ??= nowUtc;
    }

    internal void MarkDone(DateTimeOffset nowUtc)
    {
        Status = ScheduledStepStatus.Done;
        ActualEndUtc = nowUtc;
    }
}
