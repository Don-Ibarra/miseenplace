using FluentValidation;

namespace MiseEnPlace.Application.Recipes.Commands.AddCookingStep;

public sealed class AddCookingStepCommandValidator : AbstractValidator<AddCookingStepCommand>
{
    public AddCookingStepCommandValidator()
    {
        RuleFor(x => x.RecipeId).NotEmpty();
        Include(new CookingStepFieldsValidator());
    }
}
