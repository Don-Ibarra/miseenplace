namespace MiseEnPlace.Application.Abstractions;

public interface IUnitOfWork
{
    /// <summary>
    /// Persiste los cambios. Un conflicto de concurrencia optimista se traduce a
    /// <see cref="Common.Exceptions.ConcurrencyConflictException"/>.
    /// </summary>
    Task SaveChangesAsync(CancellationToken ct);
}
