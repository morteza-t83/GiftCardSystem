using GiftCardSystem.Catalog.Contracts;
using GiftCardSystem.Catalog.Domain;

namespace GiftCardSystem.Catalog.Application;

internal sealed class GiftCardCatalog(GiftCardCatalogInfo catalog) : IGiftCardCatalog
{
    public GiftCardCatalogInfo Read() => catalog;

    public bool IsValidAmount(int amountToman) =>
        GiftCardAmountRules.Accepts(catalog, amountToman);
}
