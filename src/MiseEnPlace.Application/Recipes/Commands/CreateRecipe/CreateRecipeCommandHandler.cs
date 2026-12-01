using MediatR;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Recipes.Dtos;
using MiseEnPlace.Domain.Recipes;

namespace MiseEnPlace.Application.Recipes.Commands.CreateRecipe;

public sealed class CreateRecipeCommandHandler(
    IRecipeRepository recipes, IUnitOfWork unitOfWork, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<CreateRecipeCommand, RecipeDetailDto>
{
    public async Task<RecipeDetailDto> Handle(CreateRecipeCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var recipe = Recipe.Create(currentUser.ChefId, request.Name, request.Description, request.Servings,
            timeProvider.GetUtcNow());
        recipes.Add(recipe);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return recipe.ToDetailDto();
    }
}
