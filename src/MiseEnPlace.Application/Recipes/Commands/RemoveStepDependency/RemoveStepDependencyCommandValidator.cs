using FluentValidation;

namespace MiseEnPlace.Application.Recipes.Commands.RemoveStepDependency;

public sealed class RemoveStepDependencyCommandValidator : AbstractValidator<RemoveStepDependencyCommand>
{
    public RemoveStepDependencyCommandValidator()
    {
        RuleFor(x => x.RecipeId).NotEmpty();
        RuleFor(x => x.DependencyId).NotEmpty();
    }
}
