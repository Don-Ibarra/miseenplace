using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Domain.Recipes.Exceptions;

public sealed class DuplicateStepCodeException(string stepCode)
    : DomainException("duplicate-step-code", $"Ya existe un paso con el código '{stepCode}' en la receta.")
{
    public string StepCode { get; } = stepCode;

    public override IReadOnlyDictionary<string, object?> Extensions =>
        new Dictionary<string, object?> { ["code"] = StepCode };
}
