using System.Text.RegularExpressions;
using FluentValidation;
using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Application.Recipes.Commands;

/// <summary>Campos editables de un paso, compartidos por el alta y la modificación.</summary>
public interface ICookingStepFields
{
    string Code { get; }

    string Name { get; }

    KitchenStation Station { get; }

    int DurationSeconds { get; }

    int HoldingWindowSeconds { get; }

    decimal? TargetTemperatureCelsius { get; }

    string? Instructions { get; }
}

internal sealed partial class CookingStepFieldsValidator : AbstractValidator<ICookingStepFields>
{
    public CookingStepFieldsValidator()
    {
        // El dominio normaliza a mayúsculas: "s1" es un código válido.
        RuleFor(x => x.Code).NotEmpty()
            .Must(code => StepCodeRegex().IsMatch(code.Trim().ToUpperInvariant()))
            .WithMessage($"El código debe respetar el formato {DomainLimits.StepCodePattern}.");
        RuleFor(x => x.Name).NotEmpty().MaximumLength(DomainLimits.StepNameMaxLength);
        RuleFor(x => x.Station).IsInEnum();
        RuleFor(x => x.DurationSeconds)
            .InclusiveBetween(DomainLimits.StepDurationMinSeconds, DomainLimits.StepDurationMaxSeconds);
        RuleFor(x => x.HoldingWindowSeconds)
            .InclusiveBetween(DomainLimits.HoldingWindowMinSeconds, DomainLimits.HoldingWindowMaxSeconds);
        RuleFor(x => x.TargetTemperatureCelsius!.Value)
            .InclusiveBetween(DomainLimits.TemperatureMinCelsius, DomainLimits.TemperatureMaxCelsius)
            .Must(celsius => decimal.Round(celsius, 1) == celsius)
            .WithMessage("La temperatura admite como máximo un decimal.")
            .OverridePropertyName(nameof(ICookingStepFields.TargetTemperatureCelsius))
            .When(x => x.TargetTemperatureCelsius.HasValue);
        RuleFor(x => x.Instructions).MaximumLength(DomainLimits.StepInstructionsMaxLength);
    }

    [GeneratedRegex(DomainLimits.StepCodePattern, RegexOptions.CultureInvariant)]
    private static partial Regex StepCodeRegex();
}
