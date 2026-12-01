using MediatR;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Application.Plating.Dtos;
using MiseEnPlace.Application.Recipes;
using MiseEnPlace.Domain.Plating;
using MiseEnPlace.Domain.Recipes;

namespace MiseEnPlace.Application.Plating.Queries.GetPlatingBlueprint;

public sealed class GetPlatingBlueprintQueryHandler(IRecipeRepository recipes, ICurrentUser currentUser)
    : IRequestHandler<GetPlatingBlueprintQuery, PlatingBlueprintDto>
{
    public async Task<PlatingBlueprintDto> Handle(GetPlatingBlueprintQuery request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var recipe = await recipes.GetForOwnerAsync(request.RecipeId, currentUser.ChefId, asTracking: false,
                cancellationToken)
            ?? throw new NotFoundException(nameof(Recipe));
        var blueprint = recipe.Blueprint ?? throw new NotFoundException(nameof(PlatingBlueprint));
        return blueprint.ToDto(recipe.StepCodesById());
    }
}
