using MediatR;

namespace MiseEnPlace.Application.Recipes.Commands.DeleteRecipe;

public sealed record DeleteRecipeCommand(Guid RecipeId) : IRequest<Unit>;
