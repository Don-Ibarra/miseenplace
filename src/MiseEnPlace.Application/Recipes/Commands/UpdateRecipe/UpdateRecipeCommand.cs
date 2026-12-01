using MediatR;
using MiseEnPlace.Application.Recipes.Dtos;

namespace MiseEnPlace.Application.Recipes.Commands.UpdateRecipe;

public sealed record UpdateRecipeCommand(Guid RecipeId, string Name, string? Description, int Servings)
    : IRequest<RecipeDetailDto>;
