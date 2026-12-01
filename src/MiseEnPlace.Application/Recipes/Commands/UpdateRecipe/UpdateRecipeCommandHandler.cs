using MediatR;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Application.Recipes.Dtos;
using MiseEnPlace.Domain.Recipes;

namespace MiseEnPlace.Application.Recipes.Commands.UpdateRecipe;

public sealed class UpdateRecipeCommandHandler(
    IRecipeRepository recipes, IUnitOfWork unitOfWork, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<UpdateRecipeCommand, RecipeDetailDto>
{
    public async Task<RecipeDetailDto> Handle(UpdateRecipeCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var recipe = await recipes.GetForOwnerAsync(request.RecipeId, currentUser.ChefId, asTracking: true,
                cancellationToken)
            ?? throw new NotFoundException(nameof(Recipe));
        recipe.UpdateDetails(request.Name, request.Description, request.Servings, timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return recipe.ToDetailDto();
    }
}
