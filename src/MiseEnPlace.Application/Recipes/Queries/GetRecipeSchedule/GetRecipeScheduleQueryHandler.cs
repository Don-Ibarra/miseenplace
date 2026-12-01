using MediatR;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Application.Recipes.Dtos;
using MiseEnPlace.Domain.Recipes;

namespace MiseEnPlace.Application.Recipes.Queries.GetRecipeSchedule;

/// <remarks>Un plan infactible no es un error acá: el chef necesita ver las violaciones para corregir la receta.</remarks>
public sealed class GetRecipeScheduleQueryHandler(IRecipeRepository recipes, ICurrentUser currentUser)
    : IRequestHandler<GetRecipeScheduleQuery, ScheduleDto>
{
    public async Task<ScheduleDto> Handle(GetRecipeScheduleQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var recipe = await recipes.GetForOwnerAsync(request.RecipeId, currentUser.ChefId, asTracking: false,
                cancellationToken)
            ?? throw new NotFoundException(nameof(Recipe));
        return recipe.BuildSchedule(request.TargetServeTimeUtc.ToUniversalTime()).ToDto(recipe.Id);
    }
}
