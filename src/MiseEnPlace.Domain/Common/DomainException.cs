namespace MiseEnPlace.Domain.Common;

public abstract class DomainException(string code, string message) : Exception(message)
{
    /// <summary>Slug del <c>type</c> de ProblemDetails.</summary>
    public string Code { get; } = code;

    public virtual IReadOnlyDictionary<string, object?> Extensions => new Dictionary<string, object?>();
}
