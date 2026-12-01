using FluentAssertions;
using FluentValidation.TestHelper;
using MiseEnPlace.Application.Plating.Commands.UpsertPlatingBlueprint;
using MiseEnPlace.Domain.Common;
using Xunit;

namespace MiseEnPlace.UnitTests.Application;

public class UpsertPlatingBlueprintCommandValidatorTests
{
    private static readonly Guid StepId = Guid.CreateVersion7();

    private readonly UpsertPlatingBlueprintCommandValidator _validator = new();

    private static PlatingElementInput Element(decimal xMm = 0m) =>
        new(StepId, "Quenelle de puré", xMm, 0m, 1, 80m, 40m, ElementShape.Quenelle, 45, PlatingTool.Spoon);

    private static UpsertPlatingBlueprintCommand Command(IReadOnlyList<PlatingElementInput> elements) =>
        new(Guid.CreateVersion7(), PlateShape.Round, 280, null, elements);

    [Fact]
    public void Validate_101Elements_HasElementsError()
    {
        var elements = Enumerable.Range(0, 101).Select(_ => Element()).ToList();

        var result = _validator.TestValidate(Command(elements));

        result.ShouldHaveValidationErrorFor(x => x.Elements);
    }

    [Fact]
    public void Validate_CoordinateOutOfRange_HasCoordinateError()
    {
        var result = _validator.TestValidate(Command([Element(xMm: 200.1m)]));

        result.ShouldHaveValidationErrorFor("Elements[0].XMm");
    }

    [Fact]
    public void Validate_InvalidElementInCollection_ReportsItsIndex()
    {
        var elements = new[] { Element(), Element(), Element(), Element(xMm: -250m), Element() };

        var result = _validator.TestValidate(Command(elements));

        result.ShouldHaveValidationErrorFor("Elements[3].XMm");
        result.Errors.Should().ContainSingle();
    }

    [Fact]
    public void Validate_ValidCommand_HasNoErrors()
    {
        _validator.TestValidate(Command([Element(), Element(xMm: 60m)])).ShouldNotHaveAnyValidationErrors();
    }
}
