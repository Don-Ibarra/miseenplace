namespace MiseEnPlace.Domain.Common;

public sealed class DomainValidationException(string field, string message)
    : DomainException("domain-validation", message)
{
    public string Field { get; } = field;

    public override IReadOnlyDictionary<string, object?> Extensions =>
        new Dictionary<string, object?> { ["field"] = Field };
}
