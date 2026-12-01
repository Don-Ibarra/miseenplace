using FluentValidation;

namespace MiseEnPlace.Application.Recipes.Commands.AddStepDependency;

public sealed class AddStepDependencyCommandValidator : AbstractValidator<AddStepDependencyCommand>
{
    public AddStepDependencyCommandValidator()
    {
        RuleFor(x => x.RecipeId).NotEmpty();
        RuleFor(x => x.PredecessorStepId).NotEmpty();
        RuleFor(x => x.SuccessorStepId).NotEmpty();
    }
}
