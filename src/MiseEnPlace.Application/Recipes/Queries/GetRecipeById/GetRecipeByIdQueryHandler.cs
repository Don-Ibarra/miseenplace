using MediatR;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Application.Recipes.Dtos;
using MiseEnPlace.Domain.Recipes;

namespace MiseEnPlace.Application.Recipes.Queries.GetRecipeById;

public sealed class GetRecipeByIdQueryHandler(IRecipeRepository recipes, ICurrentUser currentUser)
    : IRequestHandler<GetRecipeByIdQuery, RecipeDetailDto>
{
    public async Task<RecipeDetailDto> Handle(GetRecipeByIdQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var recipe = await recipes.GetForOwnerAsync(request.RecipeId, currentUser.ChefId, asTracking: false,
                cancellationToken)
            ?? throw new NotFoundException(nameof(Recipe));
        return recipe.ToDetailDto();
    }
}
