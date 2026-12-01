using Microsoft.EntityFrameworkCore;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Domain.Recipes;

namespace MiseEnPlace.Infrastructure.Persistence.Repositories;

internal sealed class RecipeRepository(MiseEnPlaceDbContext dbContext) : IRecipeRepository
{
    public async Task<Recipe?> GetForOwnerAsync(Guid recipeId, Guid ownerId, bool asTracking, CancellationToken ct)
    {
        var query = dbContext.Recipes
            .Where(r => r.Id == recipeId && r.OwnerId == ownerId)
            .Include(r => r.Steps)
            .Include(r => r.Dependencies)
            .Include(r => r.Blueprint)
                .ThenInclude(b => b!.Elements)
            .AsSplitQuery();

        return await (asTracking ? query : query.AsNoTracking()).SingleOrDefaultAsync(ct);
    }

    public async Task<(IReadOnlyList<Recipe> Items, int TotalCount)> ListForOwnerAsync(Guid ownerId, int page,
        int pageSize, CancellationToken ct)
    {
        var owned = dbContext.Recipes.AsNoTracking().Where(r => r.OwnerId == ownerId);
        var totalCount = await owned.CountAsync(ct);

        // El resumen expone StepCount y HasBlueprint: sin estos Include llegarían 0 y false.
        // Las dependencias y los elementos del plano no se cargan.
        var items = await owned
            .OrderByDescending(r => r.CreatedAtUtc)
            .ThenByDescending(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Include(r => r.Steps)
            .Include(r => r.Blueprint)
            .AsSplitQuery()
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public void Add(Recipe recipe) => dbContext.Recipes.Add(recipe);

    public void Remove(Recipe recipe) => dbContext.Recipes.Remove(recipe);
}
