using Microsoft.EntityFrameworkCore;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Sessions;

namespace MiseEnPlace.Infrastructure.Persistence.Repositories;

internal sealed class KitchenSessionRepository(MiseEnPlaceDbContext dbContext) : IKitchenSessionRepository
{
    public async Task<KitchenSession?> GetForOwnerAsync(Guid sessionId, Guid ownerId, bool asTracking,
        CancellationToken ct)
    {
        var query = dbContext.KitchenSessions
            .Where(s => s.Id == sessionId && s.OwnerId == ownerId)
            .Include(s => s.Steps);

        return await (asTracking ? query : query.AsNoTracking()).SingleOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> ListActiveIdsForRecipeAsync(Guid recipeId, Guid ownerId,
        CancellationToken ct) =>
        await dbContext.KitchenSessions
            .Where(s => s.RecipeId == recipeId && s.OwnerId == ownerId
                && (s.Status == KitchenSessionStatus.Planned || s.Status == KitchenSessionStatus.Running))
            .Select(s => s.Id)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<KitchenSession>> ListRunningAsync(CancellationToken ct) =>
        await dbContext.KitchenSessions
            .Where(s => s.Status == KitchenSessionStatus.Running)
            .Include(s => s.Steps)
            .ToListAsync(ct);

    public void Add(KitchenSession session) => dbContext.KitchenSessions.Add(session);
}
