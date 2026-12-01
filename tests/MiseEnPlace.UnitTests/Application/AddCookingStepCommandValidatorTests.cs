using FluentValidation.TestHelper;
using MiseEnPlace.Application.Recipes.Commands.AddCookingStep;
using MiseEnPlace.Domain.Common;
using Xunit;

namespace MiseEnPlace.UnitTests.Application;

public class AddCookingStepCommandValidatorTests
{
    private readonly AddCookingStepCommandValidator _validator = new();

    private static AddCookingStepCommand ValidCommand() =>
        new(Guid.CreateVersion7(), "S1", "Reducir demi-glace", KitchenStation.Sauce, 1800, 900, 85.5m, null);

    [Theory]
    [InlineData("-S1")]
    [InlineData("S 1")]
    [InlineData("ÑOQUI")]
    [InlineData("ABCDEFGHIJKLMNOPQ")]
    public void Validate_CodeNotMatchingPattern_HasCodeError(string code)
    {
        var result = _validator.TestValidate(ValidCommand() with { Code = code });

        result.ShouldHaveValidationErrorFor(x => x.Code);
    }

    [Fact]
    public void Validate_LowercaseCode_IsAcceptedBecauseItIsNormalized()
    {
        var result = _validator.TestValidate(ValidCommand() with { Code = "s1-pure" });

        result.ShouldNotHaveValidationErrorFor(x => x.Code);
    }

    [Fact]
    public void Validate_ZeroDuration_HasDurationError()
    {
        var result = _validator.TestValidate(ValidCommand() with { DurationSeconds = 0 });

        result.ShouldHaveValidationErrorFor(x => x.DurationSeconds);
    }

    [Fact]
    public void Validate_NegativeHoldingWindow_HasHoldingWindowError()
    {
        var result = _validator.TestValidate(ValidCommand() with { HoldingWindowSeconds = -1 });

        result.ShouldHaveValidationErrorFor(x => x.HoldingWindowSeconds);
    }

    [Fact]
    public void Validate_TemperatureWithTwoDecimals_HasTemperatureError()
    {
        var result = _validator.TestValidate(ValidCommand() with { TargetTemperatureCelsius = 85.25m });

        result.ShouldHaveValidationErrorFor(x => x.TargetTemperatureCelsius);
    }

    [Fact]
    public void Validate_ValidCommand_HasNoErrors()
    {
        _validator.TestValidate(ValidCommand()).ShouldNotHaveAnyValidationErrors();
    }
}
