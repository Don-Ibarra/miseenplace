using FluentValidation;
using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Application.Recipes.Commands.UpdateRecipe;

public sealed class UpdateRecipeCommandValidator : AbstractValidator<UpdateRecipeCommand>
{
    public UpdateRecipeCommandValidator()
    {
        RuleFor(x => x.RecipeId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty()
            .Length(DomainLimits.RecipeNameMinLength, DomainLimits.RecipeNameMaxLength);
        RuleFor(x => x.Description).MaximumLength(DomainLimits.RecipeDescriptionMaxLength);
        RuleFor(x => x.Servings).InclusiveBetween(DomainLimits.ServingsMin, DomainLimits.ServingsMax);
    }
}
