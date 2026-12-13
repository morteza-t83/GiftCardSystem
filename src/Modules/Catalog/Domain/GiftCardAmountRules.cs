using GiftCardSystem.Catalog.Contracts;

namespace GiftCardSystem.Catalog.Domain;

internal static class GiftCardAmountRules
{
    public static bool Accepts(GiftCardCatalogInfo catalog, int amount) =>
        amount >= catalog.Minimum &&
        amount <= catalog.Maximum &&
        amount % catalog.Increment == 0;

    public static bool HasValidAmounts(GiftCardCatalogInfo catalog) =>
        catalog.Minimum > 0 &&
        catalog.Maximum >= catalog.Minimum &&
        catalog.Increment > 0 &&
        Accepts(catalog, catalog.Minimum) &&
        Accepts(catalog, catalog.Maximum) &&
        catalog.PresetAmounts.Count > 0 &&
        catalog.PresetAmounts.All(amount => Accepts(catalog, amount));
}
