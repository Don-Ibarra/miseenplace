namespace MiseEnPlace.Application.Abstractions;

public interface ICurrentUser
{
    /// <summary>Chef autenticado. Lanza <see cref="UnauthorizedAccessException"/> si no hay usuario.</summary>
    Guid ChefId { get; }
}
