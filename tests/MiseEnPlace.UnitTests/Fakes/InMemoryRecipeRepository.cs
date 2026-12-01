using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Domain.Recipes;

namespace MiseEnPlace.UnitTests.Fakes;

public sealed class InMemoryRecipeRepository : IRecipeRepository
{
    private readonly List<Recipe> _recipes = [];

    public IReadOnlyList<Recipe> Items => _recipes;

    public InMemoryRecipeRepository(params Recipe[] recipes) => _recipes.AddRange(recipes);

    public Task<Recipe?> GetForOwnerAsync(Guid recipeId, Guid ownerId, bool asTracking, CancellationToken ct) =>
        Task.FromResult(_recipes.Find(r => r.Id == recipeId && r.OwnerId == ownerId));

    public Task<(IReadOnlyList<Recipe> Items, int TotalCount)> ListForOwnerAsync(Guid ownerId, int page,
        int pageSize, CancellationToken ct)
    {
        var owned = _recipes.Where(r => r.OwnerId == ownerId).OrderByDescending(r => r.CreatedAtUtc).ToList();
        IReadOnlyList<Recipe> items = owned.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult((items, owned.Count));
    }

    public void Add(Recipe recipe) => _recipes.Add(recipe);

    public void Remove(Recipe recipe) => _recipes.Remove(recipe);
}
