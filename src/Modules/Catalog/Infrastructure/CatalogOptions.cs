using GiftCardSystem.Catalog.Contracts;

namespace GiftCardSystem.Catalog.Infrastructure;

internal sealed class CatalogOptions
{
    public int[] PresetAmounts { get; set; } = [];
    public int Minimum { get; set; }
    public int Maximum { get; set; }
    public int Increment { get; set; }

    public GiftCardCatalogInfo ToInfo() =>
        new(Array.AsReadOnly(PresetAmounts), Minimum, Maximum, Increment);
}
