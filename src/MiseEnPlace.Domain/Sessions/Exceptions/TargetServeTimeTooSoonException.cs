using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Domain.Sessions.Exceptions;

public sealed class TargetServeTimeTooSoonException(DateTimeOffset earliestFeasibleServeTimeUtc)
    : DomainException("target-serve-time-too-soon",
        $"No da el tiempo para servir a esa hora. Lo más temprano posible es {earliestFeasibleServeTimeUtc:O}.")
{
    public DateTimeOffset EarliestFeasibleServeTimeUtc { get; } = earliestFeasibleServeTimeUtc;

    public override IReadOnlyDictionary<string, object?> Extensions =>
        new Dictionary<string, object?> { ["earliestFeasibleServeTimeUtc"] = EarliestFeasibleServeTimeUtc };
}
