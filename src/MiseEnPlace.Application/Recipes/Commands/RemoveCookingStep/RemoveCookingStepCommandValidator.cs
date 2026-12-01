using FluentValidation;

namespace MiseEnPlace.Application.Recipes.Commands.RemoveCookingStep;

public sealed class RemoveCookingStepCommandValidator : AbstractValidator<RemoveCookingStepCommand>
{
    public RemoveCookingStepCommandValidator()
    {
        RuleFor(x => x.RecipeId).NotEmpty();
        RuleFor(x => x.StepId).NotEmpty();
    }
}
