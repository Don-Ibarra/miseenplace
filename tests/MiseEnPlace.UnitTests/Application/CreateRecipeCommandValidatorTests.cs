using FluentValidation.TestHelper;
using MiseEnPlace.Application.Recipes.Commands.CreateRecipe;
using Xunit;

namespace MiseEnPlace.UnitTests.Application;

public class CreateRecipeCommandValidatorTests
{
    private readonly CreateRecipeCommandValidator _validator = new();

    [Fact]
    public void Validate_NameTooShort_HasNameError()
    {
        var result = _validator.TestValidate(new CreateRecipeCommand("Ab", null, 2));

        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public void Validate_ServingsOutOfRange_HasServingsError(int servings)
    {
        var result = _validator.TestValidate(new CreateRecipeCommand("Lomo con puré", null, servings));

        result.ShouldHaveValidationErrorFor(x => x.Servings);
    }

    [Fact]
    public void Validate_ValidCommand_HasNoErrors()
    {
        var result = _validator.TestValidate(new CreateRecipeCommand("Lomo con puré", "Clásico de bodegón", 4));

        result.ShouldNotHaveAnyValidationErrors();
    }
}
