using GiftCardSystem.Catalog.Contracts;

namespace GiftCardSystem.Catalog.Infrastructure;

internal sealed class CatalogOptions
{
    public int[] PresetAmountsToman { get; set; } = [];
    public int MinimumToman { get; set; }
    public int MaximumToman { get; set; }
    public int IncrementToman { get; set; }

    public GiftCardCatalogInfo ToInfo() =>
        new(Array.AsReadOnly(PresetAmountsToman), MinimumToman, MaximumToman, IncrementToman);
}
