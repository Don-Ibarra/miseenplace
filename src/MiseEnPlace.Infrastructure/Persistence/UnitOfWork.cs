using Microsoft.EntityFrameworkCore;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Domain.Sessions;

namespace MiseEnPlace.Infrastructure.Persistence;

internal sealed class UnitOfWork(MiseEnPlaceDbContext dbContext) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken ct)
    {
        TouchSessionsWithModifiedSteps();
        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyConflictException(ex);
        }
    }

    /// <summary>
    /// El <c>xmin</c> de la sesión solo se compara si su fila entra en el UPDATE. Iniciar o completar un paso cambia
    /// únicamente <c>scheduled_steps</c>: sin esto, dos operaciones concurrentes sobre el mismo paso ganarían las dos.
    /// </summary>
    private void TouchSessionsWithModifiedSteps()
    {
        var sessionIds = dbContext.ChangeTracker.Entries<ScheduledStep>()
            .Where(e => e.State == EntityState.Modified)
            .Select(e => e.Entity.SessionId)
            .ToHashSet();
        if (sessionIds.Count == 0)
        {
            return;
        }

        foreach (var session in dbContext.ChangeTracker.Entries<KitchenSession>()
                     .Where(e => e.State == EntityState.Unchanged && sessionIds.Contains(e.Entity.Id)))
        {
            session.Property(s => s.Status).IsModified = true;
        }
    }
}
