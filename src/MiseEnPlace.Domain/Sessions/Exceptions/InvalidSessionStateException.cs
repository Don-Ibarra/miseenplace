using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Domain.Sessions.Exceptions;

public sealed class InvalidSessionStateException(KitchenSessionStatus currentStatus, string attemptedAction)
    : DomainException("invalid-session-state",
        $"No se puede ejecutar '{attemptedAction}' con la sesión en estado '{currentStatus}'.")
{
    public KitchenSessionStatus CurrentStatus { get; } = currentStatus;

    public string AttemptedAction { get; } = attemptedAction;

    public override IReadOnlyDictionary<string, object?> Extensions => new Dictionary<string, object?>
    {
        ["currentStatus"] = CurrentStatus.ToString(),
        ["attemptedAction"] = AttemptedAction,
    };
}
