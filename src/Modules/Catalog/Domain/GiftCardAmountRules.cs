using GiftCardSystem.Catalog.Contracts;

namespace GiftCardSystem.Catalog.Domain;

internal static class GiftCardAmountRules
{
    public static bool Accepts(GiftCardCatalogInfo catalog, int amountToman) =>
        amountToman >= catalog.MinimumToman &&
        amountToman <= catalog.MaximumToman &&
        amountToman % catalog.IncrementToman == 0;

    public static bool HasValidAmounts(GiftCardCatalogInfo catalog) =>
        catalog.MinimumToman > 0 &&
        catalog.MaximumToman >= catalog.MinimumToman &&
        catalog.IncrementToman > 0 &&
        Accepts(catalog, catalog.MinimumToman) &&
        Accepts(catalog, catalog.MaximumToman) &&
        catalog.PresetAmountsToman.Count > 0 &&
        catalog.PresetAmountsToman.All(amount => Accepts(catalog, amount));
}
