using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Sessions;

namespace MiseEnPlace.UnitTests.Fakes;

public sealed class InMemoryKitchenSessionRepository : IKitchenSessionRepository
{
    private readonly List<KitchenSession> _sessions = [];

    public IReadOnlyList<KitchenSession> Items => _sessions;

    public InMemoryKitchenSessionRepository(params KitchenSession[] sessions) => _sessions.AddRange(sessions);

    public Task<KitchenSession?> GetForOwnerAsync(Guid sessionId, Guid ownerId, bool asTracking,
        CancellationToken ct) =>
        Task.FromResult(_sessions.Find(s => s.Id == sessionId && s.OwnerId == ownerId));

    public Task<IReadOnlyList<Guid>> ListActiveIdsForRecipeAsync(Guid recipeId, Guid ownerId, CancellationToken ct)
    {
        IReadOnlyList<Guid> ids = _sessions
            .Where(s => s.RecipeId == recipeId && s.OwnerId == ownerId
                && s.Status is KitchenSessionStatus.Planned or KitchenSessionStatus.Running)
            .Select(s => s.Id)
            .ToList();
        return Task.FromResult(ids);
    }

    public Task<IReadOnlyList<KitchenSession>> ListRunningAsync(CancellationToken ct)
    {
        IReadOnlyList<KitchenSession> running =
            _sessions.Where(s => s.Status == KitchenSessionStatus.Running).ToList();
        return Task.FromResult(running);
    }

    public void Add(KitchenSession session) => _sessions.Add(session);
}
