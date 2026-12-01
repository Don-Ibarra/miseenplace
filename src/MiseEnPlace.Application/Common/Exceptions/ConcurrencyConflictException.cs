namespace MiseEnPlace.Application.Common.Exceptions;

public sealed class ConcurrencyConflictException(Exception? innerException = null)
    : Exception("El recurso fue modificado por otra operación. Volvé a leerlo y reintentá.", innerException)
{
    public const string Code = "concurrency-conflict";
}
