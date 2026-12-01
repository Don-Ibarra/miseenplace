using MediatR;
using MiseEnPlace.Application.Recipes.Dtos;

namespace MiseEnPlace.Application.Recipes.Queries.GetRecipeById;

public sealed record GetRecipeByIdQuery(Guid RecipeId) : IRequest<RecipeDetailDto>;
