using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Domain.Plating;

public sealed class ElementOutsidePlateException(
    string label, decimal xMm, decimal yMm, decimal footprintMm, int plateDiameterMm)
    : DomainException("element-outside-plate", $"El elemento '{label}' queda fuera del plato.")
{
    public string Label { get; } = label;

    public decimal XMm { get; } = xMm;

    public decimal YMm { get; } = yMm;

    public decimal FootprintMm { get; } = footprintMm;

    public int PlateDiameterMm { get; } = plateDiameterMm;

    public override IReadOnlyDictionary<string, object?> Extensions => new Dictionary<string, object?>
    {
        ["label"] = Label,
        ["xMm"] = XMm,
        ["yMm"] = YMm,
        ["footprintMm"] = FootprintMm,
        ["plateDiameterMm"] = PlateDiameterMm,
    };
}
