using MediatR;
using MiseEnPlace.Application.Recipes.Dtos;

namespace MiseEnPlace.Application.Recipes.Commands.CreateRecipe;

public sealed record CreateRecipeCommand(string Name, string? Description, int Servings) : IRequest<RecipeDetailDto>;
