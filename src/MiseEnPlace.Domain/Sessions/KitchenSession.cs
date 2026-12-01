using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Recipes;
using MiseEnPlace.Domain.Recipes.Exceptions;
using MiseEnPlace.Domain.Scheduling;
using MiseEnPlace.Domain.Scheduling.Exceptions;
using MiseEnPlace.Domain.Sessions.Exceptions;

namespace MiseEnPlace.Domain.Sessions;

/// <summary>
/// Un servicio en vivo de una receta. Guarda una copia del plan para que editar la receta
/// después no cambie una sesión ya creada.
/// </summary>
public sealed class KitchenSession : Entity, IAggregateRoot
{
    private readonly List<ScheduledStep> _steps = [];

    private KitchenSession(Guid ownerId, Guid recipeId, string recipeName, DateTimeOffset createdAtUtc)
    {
        OwnerId = ownerId;
        RecipeId = recipeId;
        RecipeName = recipeName;
        CreatedAtUtc = createdAtUtc;
        Status = KitchenSessionStatus.Planned;
    }

    public Guid OwnerId { get; private set; }

    /// <summary>Referencia por Id, sin FK: la receta puede cambiar o borrarse sin tocar la sesión.</summary>
    public Guid RecipeId { get; private set; }

    public string RecipeName { get; private set; }

    public KitchenSessionStatus Status { get; private set; }

    public DateTimeOffset TargetServeTimeUtc { get; private set; }

    public DateTimeOffset PlanStartUtc { get; private set; }

    public int MakespanSeconds { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset? StartedAtUtc { get; private set; }

    public DateTimeOffset? CompletedAtUtc { get; private set; }

    public DateTimeOffset? CancelledAtUtc { get; private set; }

    public IReadOnlyCollection<ScheduledStep> Steps => _steps.AsReadOnly();

    public static KitchenSession Create(Recipe recipe, DateTimeOffset targetServeTimeUtc, DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        Guard.AgainstNonUtc(targetServeTimeUtc, nameof(TargetServeTimeUtc));
        if (targetServeTimeUtc > nowUtc.AddDays(DomainLimits.MaxServeHorizonDays))
        {
            throw new DomainValidationException(nameof(TargetServeTimeUtc),
                $"La hora de servicio no puede estar a más de {DomainLimits.MaxServeHorizonDays} días.");
        }

        var schedule = recipe.BuildSchedule(targetServeTimeUtc);
        if (!schedule.IsFeasible)
        {
            throw new ThermalWindowViolationException(schedule.Violations);
        }

        if (schedule.PlanStartUtc < nowUtc)
        {
            throw new TargetServeTimeTooSoonException(nowUtc.AddSeconds(schedule.MakespanSeconds));
        }

        var session = new KitchenSession(recipe.OwnerId, recipe.Id, recipe.Name, nowUtc)
        {
            TargetServeTimeUtc = schedule.TargetServeTimeUtc,
            PlanStartUtc = schedule.PlanStartUtc,
            MakespanSeconds = schedule.MakespanSeconds,
        };
        session._steps.AddRange(schedule.Steps.Select(s => new ScheduledStep(session.Id, s)));
        return session;
    }

    public void Start(DateTimeOffset nowUtc)
    {
        EnsureStatus(nameof(Start), KitchenSessionStatus.Planned);
        Status = KitchenSessionStatus.Running;
        StartedAtUtc = nowUtc;
    }

    public StepStartResult StartStep(Guid stepId, DateTimeOffset nowUtc)
    {
        EnsureStatus(nameof(StartStep), KitchenSessionStatus.Running);
        var step = FindStep(stepId);
        if (step.Status != ScheduledStepStatus.Pending)
        {
            throw new InvalidStepStateException(step.Code, step.Status, nameof(StartStep));
        }

        var pending = PendingPredecessorCodes(step);
        if (pending.Count > 0)
        {
            throw new StepNotReadyException(step.Code, pending);
        }

        step.MarkStarted(nowUtc);
        return new StepStartResult(step, (int)(nowUtc - step.PlannedStartUtc).TotalSeconds);
    }

    public StepCompletionResult CompleteStep(Guid stepId, DateTimeOffset nowUtc)
    {
        EnsureStatus(nameof(CompleteStep), KitchenSessionStatus.Running);
        var step = FindStep(stepId);
        if (step.Status != ScheduledStepStatus.InProgress)
        {
            throw new InvalidStepStateException(step.Code, step.Status, nameof(CompleteStep));
        }

        step.MarkDone(nowUtc);
        var unblocked = OrderedSteps()
            .Where(s => s.Status == ScheduledStepStatus.Pending
                && s.PredecessorStepIds.Contains(step.StepId)
                && PendingPredecessorCodes(s).Count == 0)
            .ToList();

        int? serveDeviation = null;
        if (_steps.TrueForAll(s => s.Status == ScheduledStepStatus.Done))
        {
            Status = KitchenSessionStatus.Completed;
            CompletedAtUtc = nowUtc;
            serveDeviation = (int)(nowUtc - TargetServeTimeUtc).TotalSeconds;
        }

        return new StepCompletionResult(step, unblocked, serveDeviation is not null, serveDeviation);
    }

    public void Cancel(DateTimeOffset nowUtc)
    {
        EnsureStatus(nameof(Cancel), KitchenSessionStatus.Planned, KitchenSessionStatus.Running);
        Status = KitchenSessionStatus.Cancelled;
        CancelledAtUtc = nowUtc;
    }

    /// <summary>
    /// Alertas vencidas al momento <paramref name="nowUtc"/>. Idempotente: cada alerta sale como máximo una vez
    /// por paso y tipo porque queda registrada en las columnas <c>*NotifiedAtUtc</c>.
    /// </summary>
    public IReadOnlyList<KitchenAlert> CollectDueAlerts(DateTimeOffset nowUtc, KitchenAlertSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (Status != KitchenSessionStatus.Running)
        {
            return [];
        }

        var alerts = new List<KitchenAlert>();
        foreach (var step in OrderedSteps())
        {
            if (step.Status == ScheduledStepStatus.Pending)
            {
                CollectPendingStepAlerts(step, nowUtc, settings, alerts);
            }

            if (step.Status == ScheduledStepStatus.Done && step.HoldingExceededNotifiedAtUtc is null)
            {
                CollectHoldingAlert(step, nowUtc, alerts);
            }
        }

        return alerts;
    }

    private void CollectPendingStepAlerts(ScheduledStep step, DateTimeOffset nowUtc, KitchenAlertSettings settings,
        List<KitchenAlert> alerts)
    {
        var untilStart = (step.PlannedStartUtc - nowUtc).TotalSeconds;

        if (step.UpcomingNotifiedAtUtc is null && untilStart > 0 && untilStart <= settings.UpcomingLeadSeconds)
        {
            alerts.Add(Alert(KitchenAlertType.StepUpcoming, step, (int)Math.Ceiling(untilStart), []));
            step.UpcomingNotifiedAtUtc = nowUtc;
        }

        if (step.DueNotifiedAtUtc is null && untilStart <= 0)
        {
            alerts.Add(Alert(KitchenAlertType.StepDue, step, 0, PendingPredecessorCodes(step)));
            step.DueNotifiedAtUtc = nowUtc;
            // No tiene sentido avisar "se viene" algo que ya está vencido.
            step.UpcomingNotifiedAtUtc ??= nowUtc;
        }

        var lateSeconds = -untilStart;
        if (step.IsCritical && step.DelayNotifiedAtUtc is null && lateSeconds >= settings.DelayToleranceSeconds)
        {
            alerts.Add(Alert(KitchenAlertType.CriticalStepDelayed, step, (int)Math.Floor(lateSeconds), []));
            step.DelayNotifiedAtUtc = nowUtc;
        }
    }

    private void CollectHoldingAlert(ScheduledStep step, DateTimeOffset nowUtc, List<KitchenAlert> alerts)
    {
        var waitingConsumers = OrderedByCode(_steps
            .Where(s => s.Status == ScheduledStepStatus.Pending && s.PredecessorStepIds.Contains(step.StepId)));
        var elapsed = (int)Math.Floor((nowUtc - step.ActualEndUtc!.Value).TotalSeconds);

        if (waitingConsumers.Count > 0 && elapsed > step.HoldingWindowSeconds)
        {
            alerts.Add(Alert(KitchenAlertType.HoldingWindowExceeded, step, elapsed - step.HoldingWindowSeconds,
                waitingConsumers));
            step.HoldingExceededNotifiedAtUtc = nowUtc;
        }
    }

    private static KitchenAlert Alert(KitchenAlertType type, ScheduledStep step, int seconds,
        IReadOnlyList<string> relatedStepCodes) =>
        new(type, step.StepId, step.Code, step.Name, step.Station, step.PlannedStartUtc, seconds, relatedStepCodes);

    private List<string> PendingPredecessorCodes(ScheduledStep step) =>
        OrderedByCode(_steps.Where(s => s.Status != ScheduledStepStatus.Done && step.PredecessorStepIds.Contains(s.StepId)));

    private static List<string> OrderedByCode(IEnumerable<ScheduledStep> steps) =>
        steps.Select(s => s.Code).Order(StringComparer.Ordinal).ToList();

    private IEnumerable<ScheduledStep> OrderedSteps() =>
        _steps.OrderBy(s => s.PlannedStartUtc).ThenBy(s => s.Code, StringComparer.Ordinal);

    private ScheduledStep FindStep(Guid stepId) =>
        _steps.Find(s => s.StepId == stepId) ?? throw new UnknownStepReferenceException(stepId);

    private void EnsureStatus(string attemptedAction, params KitchenSessionStatus[] allowed)
    {
        if (!allowed.Contains(Status))
        {
            throw new InvalidSessionStateException(Status, attemptedAction);
        }
    }
}
