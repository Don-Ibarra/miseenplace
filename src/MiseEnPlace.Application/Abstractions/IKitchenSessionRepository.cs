using MiseEnPlace.Domain.Sessions;

namespace MiseEnPlace.Application.Abstractions;

public interface IKitchenSessionRepository
{
    Task<KitchenSession?> GetForOwnerAsync(Guid sessionId, Guid ownerId, bool asTracking, CancellationToken ct);

    /// <summary>Sesiones <c>Planned</c> o <c>Running</c> de la receta.</summary>
    Task<IReadOnlyList<Guid>> ListActiveIdsForRecipeAsync(Guid recipeId, Guid ownerId, CancellationToken ct);

    /// <summary>Sin filtro de dueño: uso exclusivo del ticker de alertas, que es un proceso interno.</summary>
    Task<IReadOnlyList<KitchenSession>> ListRunningAsync(CancellationToken ct);

    void Add(KitchenSession session);
}
