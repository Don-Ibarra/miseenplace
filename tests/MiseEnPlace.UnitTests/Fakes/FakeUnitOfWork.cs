using MiseEnPlace.Application.Abstractions;

namespace MiseEnPlace.UnitTests.Fakes;

public sealed class FakeUnitOfWork : IUnitOfWork
{
    public int SaveChangesCount { get; private set; }

    /// <summary>Si se asigna, cada guardado lanza la excepción que devuelve (y no cuenta como guardado).</summary>
    public Func<Exception>? FailWith { get; set; }

    public Task SaveChangesAsync(CancellationToken ct)
    {
        if (FailWith is not null)
        {
            throw FailWith();
        }

        SaveChangesCount++;
        return Task.CompletedTask;
    }
}
