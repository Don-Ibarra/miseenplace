using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Domain.Sessions.Exceptions;

public sealed class InvalidStepStateException(string stepCode, ScheduledStepStatus currentStatus, string attemptedAction)
    : DomainException("invalid-step-state",
        $"No se puede ejecutar '{attemptedAction}' sobre el paso '{stepCode}' en estado '{currentStatus}'.")
{
    public string StepCode { get; } = stepCode;

    public ScheduledStepStatus CurrentStatus { get; } = currentStatus;

    public string AttemptedAction { get; } = attemptedAction;

    public override IReadOnlyDictionary<string, object?> Extensions => new Dictionary<string, object?>
    {
        ["stepCode"] = StepCode,
        ["currentStatus"] = CurrentStatus.ToString(),
        ["attemptedAction"] = AttemptedAction,
    };
}
