using MiseEnPlace.Domain.Recipes;

namespace MiseEnPlace.Application.Abstractions;

/// <summary>Toda lectura filtra por dueño: una receta ajena es indistinguible de una inexistente.</summary>
public interface IRecipeRepository
{
    /// <summary>Incluye pasos, dependencias y el plano de emplatado con sus elementos.</summary>
    Task<Recipe?> GetForOwnerAsync(Guid recipeId, Guid ownerId, bool asTracking, CancellationToken ct);

    /// <summary>Sin el grafo, ordenadas por <c>CreatedAtUtc</c> descendente.</summary>
    Task<(IReadOnlyList<Recipe> Items, int TotalCount)> ListForOwnerAsync(Guid ownerId, int page, int pageSize,
        CancellationToken ct);

    void Add(Recipe recipe);

    void Remove(Recipe recipe);
}
