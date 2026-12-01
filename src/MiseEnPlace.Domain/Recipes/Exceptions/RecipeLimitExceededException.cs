using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Domain.Recipes.Exceptions;

public sealed class RecipeLimitExceededException(string limit, int maxAllowed)
    : DomainException("recipe-limit-exceeded", $"Se superó el límite '{limit}' (máximo {maxAllowed}).")
{
    public string Limit { get; } = limit;

    public int MaxAllowed { get; } = maxAllowed;

    public override IReadOnlyDictionary<string, object?> Extensions => new Dictionary<string, object?>
    {
        ["limit"] = Limit,
        ["maxAllowed"] = MaxAllowed,
    };
}
