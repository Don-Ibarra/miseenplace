using MediatR;
using MiseEnPlace.Application.Common.Paging;
using MiseEnPlace.Application.Recipes.Dtos;

namespace MiseEnPlace.Application.Recipes.Queries.ListRecipes;

public sealed record ListRecipesQuery(int Page, int PageSize) : IRequest<PagedResult<RecipeSummaryDto>>;
