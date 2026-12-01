using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Domain.Sessions.Exceptions;

public sealed class StepNotReadyException(string stepCode, IReadOnlyList<string> pendingPredecessors)
    : DomainException("step-not-ready",
        $"El paso '{stepCode}' todavía espera a: {string.Join(", ", pendingPredecessors)}.")
{
    public string StepCode { get; } = stepCode;

    public IReadOnlyList<string> PendingPredecessors { get; } = pendingPredecessors;

    public override IReadOnlyDictionary<string, object?> Extensions => new Dictionary<string, object?>
    {
        ["stepCode"] = StepCode,
        ["pendingPredecessors"] = PendingPredecessors,
    };
}
