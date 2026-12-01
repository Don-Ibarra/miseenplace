using Microsoft.EntityFrameworkCore;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Common.Exceptions;

namespace MiseEnPlace.Infrastructure.Persistence;

internal sealed class UnitOfWork(MiseEnPlaceDbContext dbContext) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyConflictException(ex);
        }
    }
}
