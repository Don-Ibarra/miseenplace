using FluentValidation;
using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Application.Plating.Commands.UpsertPlatingBlueprint;

public sealed class UpsertPlatingBlueprintCommandValidator : AbstractValidator<UpsertPlatingBlueprintCommand>
{
    public UpsertPlatingBlueprintCommandValidator()
    {
        RuleFor(x => x.RecipeId).NotEmpty();
        RuleFor(x => x.PlateShape).IsInEnum();
        RuleFor(x => x.PlateDiameterMm)
            .InclusiveBetween(DomainLimits.PlateDiameterMinMm, DomainLimits.PlateDiameterMaxMm);
        RuleFor(x => x.Notes).MaximumLength(DomainLimits.BlueprintNotesMaxLength);
        RuleFor(x => x.Elements).NotNull()
            .Must(elements => elements.Count <= DomainLimits.MaxPlatingElements)
            .WithMessage($"El plano admite como máximo {DomainLimits.MaxPlatingElements} elementos.");
        RuleForEach(x => x.Elements).SetValidator(new PlatingElementInputValidator());
    }
}

public sealed class PlatingElementInputValidator : AbstractValidator<PlatingElementInput>
{
    public PlatingElementInputValidator()
    {
        RuleFor(x => x.SourceStepId).NotEmpty();
        RuleFor(x => x.Label).NotEmpty().MaximumLength(DomainLimits.ElementLabelMaxLength);
        RuleFor(x => x.XMm).InclusiveBetween(DomainLimits.CoordinateMinMm, DomainLimits.CoordinateMaxMm);
        RuleFor(x => x.YMm).InclusiveBetween(DomainLimits.CoordinateMinMm, DomainLimits.CoordinateMaxMm);
        RuleFor(x => x.Layer).InclusiveBetween(DomainLimits.LayerMin, DomainLimits.LayerMax);
        RuleFor(x => x.WeightGrams).InclusiveBetween(DomainLimits.WeightGramsMin, DomainLimits.WeightGramsMax);
        RuleFor(x => x.FootprintMm).InclusiveBetween(DomainLimits.FootprintMinMm, DomainLimits.FootprintMaxMm);
        RuleFor(x => x.Shape).IsInEnum();
        RuleFor(x => x.RotationDegrees)
            .InclusiveBetween(DomainLimits.RotationMinDegrees, DomainLimits.RotationMaxDegrees);
        RuleFor(x => x.Tool).IsInEnum();
    }
}
