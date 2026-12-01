namespace MiseEnPlace.Domain.Scheduling;

/// <summary>La salida de un paso espera a un consumidor más de lo que aguanta su ventana térmica.</summary>
public sealed record ThermalViolation(
    Guid StepId,
    string StepCode,
    Guid ConsumerStepId,
    string ConsumerStepCode,
    int WaitSeconds,
    int HoldingWindowSeconds,
    int ExcessSeconds);
