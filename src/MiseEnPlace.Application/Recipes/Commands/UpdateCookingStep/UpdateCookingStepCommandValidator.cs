using FluentValidation;

namespace MiseEnPlace.Application.Recipes.Commands.UpdateCookingStep;

public sealed class UpdateCookingStepCommandValidator : AbstractValidator<UpdateCookingStepCommand>
{
    public UpdateCookingStepCommandValidator()
    {
        RuleFor(x => x.RecipeId).NotEmpty();
        RuleFor(x => x.StepId).NotEmpty();
        Include(new CookingStepFieldsValidator());
    }
}
