using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Domain.Sessions;

/// <param name="DeviationSeconds">Inicio real menos inicio planificado (negativo = adelantado).</param>
public sealed record StepStartResult(ScheduledStep Step, int DeviationSeconds);

/// <param name="ServeDeviationSeconds">Fin real menos hora objetivo, solo si la sesión se completó.</param>
public sealed record StepCompletionResult(
    ScheduledStep Step,
    IReadOnlyList<ScheduledStep> UnblockedSteps,
    bool SessionCompleted,
    int? ServeDeviationSeconds);

public sealed record KitchenAlertSettings(int UpcomingLeadSeconds, int DelayToleranceSeconds);

/// <param name="Seconds">
/// <c>StepUpcoming</c>: faltan para el inicio · <c>StepDue</c>: 0 · <c>CriticalStepDelayed</c>: retraso ·
/// <c>HoldingWindowExceeded</c>: exceso sobre la ventana.
/// </param>
/// <param name="RelatedStepCodes">
/// <c>StepDue</c>: predecesores sin terminar · <c>HoldingWindowExceeded</c>: consumidores pendientes · resto: vacía.
/// </param>
public sealed record KitchenAlert(
    KitchenAlertType Type,
    Guid StepId,
    string StepCode,
    string StepName,
    KitchenStation Station,
    DateTimeOffset PlannedStartUtc,
    int Seconds,
    IReadOnlyList<string> RelatedStepCodes);
