using FluentValidation;

namespace MiseEnPlace.Application.Recipes.Queries.ListRecipes;

public sealed class ListRecipesQueryValidator : AbstractValidator<ListRecipesQuery>
{
    public const int MaxPageSize = 50;

    public ListRecipesQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, MaxPageSize);
    }
}
