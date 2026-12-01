using System.Text.RegularExpressions;
using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Domain.Recipes;

public sealed partial class CookingStep : Entity
{
    // Para EF Core: materializa desde la base sin pasar por las validaciones de la definición.
    private CookingStep()
    {
        Code = string.Empty;
        Name = string.Empty;
    }

    internal CookingStep(Guid recipeId, CookingStepDefinition definition)
    {
        RecipeId = recipeId;
        Code = string.Empty;
        Name = string.Empty;
        Apply(definition);
    }

    public Guid RecipeId { get; private set; }

    public string Code { get; private set; }

    public string Name { get; private set; }

    public KitchenStation Station { get; private set; }

    public int DurationSeconds { get; private set; }

    /// <summary>Segundos que la salida del paso aguanta antes de consumirse (0 = inmediato).</summary>
    public int HoldingWindowSeconds { get; private set; }

    public decimal? TargetTemperatureCelsius { get; private set; }

    public string? Instructions { get; private set; }

    /// <summary>Valida la definición completa antes de asignar, para no dejar el paso a medio modificar.</summary>
    internal void Apply(CookingStepDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        var code = NormalizeCode(definition.Code);
        var name = Guard.AgainstNullOrWhiteSpace(definition.Name, nameof(Name), DomainLimits.StepNameMaxLength);
        var station = Guard.AgainstUndefinedEnum(definition.Station, nameof(Station));
        var duration = Guard.AgainstOutOfRange(definition.DurationSeconds,
            DomainLimits.StepDurationMinSeconds, DomainLimits.StepDurationMaxSeconds, nameof(DurationSeconds));
        var holding = Guard.AgainstOutOfRange(definition.HoldingWindowSeconds,
            DomainLimits.HoldingWindowMinSeconds, DomainLimits.HoldingWindowMaxSeconds, nameof(HoldingWindowSeconds));
        var temperature = ValidateTemperature(definition.TargetTemperatureCelsius);
        var instructions = Guard.AgainstTooLong(definition.Instructions, nameof(Instructions),
            DomainLimits.StepInstructionsMaxLength);

        Code = code;
        Name = name;
        Station = station;
        DurationSeconds = duration;
        HoldingWindowSeconds = holding;
        TargetTemperatureCelsius = temperature;
        Instructions = instructions;
    }

    internal static string NormalizeCode(string? code)
    {
        var normalized = Guard.AgainstNullOrWhiteSpace(code, nameof(Code), int.MaxValue).ToUpperInvariant();
        if (!StepCodeRegex().IsMatch(normalized))
        {
            throw new DomainValidationException(nameof(Code),
                $"El código '{normalized}' no respeta el formato {DomainLimits.StepCodePattern}.");
        }

        return normalized;
    }

    private static decimal? ValidateTemperature(decimal? value)
    {
        if (value is not { } celsius)
        {
            return null;
        }

        Guard.AgainstOutOfRange(celsius, DomainLimits.TemperatureMinCelsius, DomainLimits.TemperatureMaxCelsius,
            nameof(TargetTemperatureCelsius));
        if (decimal.Round(celsius, 1) != celsius)
        {
            throw new DomainValidationException(nameof(TargetTemperatureCelsius),
                "La temperatura admite como máximo un decimal.");
        }

        return celsius;
    }

    [GeneratedRegex(DomainLimits.StepCodePattern, RegexOptions.CultureInvariant)]
    private static partial Regex StepCodeRegex();
}
