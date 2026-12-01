using MediatR;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Common.Paging;
using MiseEnPlace.Application.Recipes.Dtos;

namespace MiseEnPlace.Application.Recipes.Queries.ListRecipes;

public sealed class ListRecipesQueryHandler(IRecipeRepository recipes, ICurrentUser currentUser)
    : IRequestHandler<ListRecipesQuery, PagedResult<RecipeSummaryDto>>
{
    public async Task<PagedResult<RecipeSummaryDto>> Handle(ListRecipesQuery request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var (items, totalCount) = await recipes.ListForOwnerAsync(currentUser.ChefId, request.Page,
            request.PageSize, cancellationToken);
        return new PagedResult<RecipeSummaryDto>([.. items.Select(r => r.ToSummaryDto())], request.Page,
            request.PageSize, totalCount);
    }
}
