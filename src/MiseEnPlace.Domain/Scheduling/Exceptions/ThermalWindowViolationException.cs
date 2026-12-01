using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Domain.Scheduling.Exceptions;

public sealed class ThermalWindowViolationException(IReadOnlyList<ThermalViolation> violations)
    : DomainException("thermal-window-violation",
        "Hay salidas que esperarían más que su ventana térmica. Dividí esos pasos en dos tandas, una por consumidor.")
{
    public IReadOnlyList<ThermalViolation> Violations { get; } = violations;

    public override IReadOnlyDictionary<string, object?> Extensions =>
        new Dictionary<string, object?> { ["violations"] = Violations };
}
