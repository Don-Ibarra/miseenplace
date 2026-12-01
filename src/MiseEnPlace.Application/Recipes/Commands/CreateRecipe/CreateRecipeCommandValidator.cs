using FluentValidation;
using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Application.Recipes.Commands.CreateRecipe;

public sealed class CreateRecipeCommandValidator : AbstractValidator<CreateRecipeCommand>
{
    public CreateRecipeCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty()
            .Length(DomainLimits.RecipeNameMinLength, DomainLimits.RecipeNameMaxLength);
        RuleFor(x => x.Description).MaximumLength(DomainLimits.RecipeDescriptionMaxLength);
        RuleFor(x => x.Servings).InclusiveBetween(DomainLimits.ServingsMin, DomainLimits.ServingsMax);
    }
}
