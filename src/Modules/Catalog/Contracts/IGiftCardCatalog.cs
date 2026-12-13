namespace GiftCardSystem.Catalog.Contracts;

public interface IGiftCardCatalog
{
    GiftCardCatalogInfo Read();
    bool IsValidAmount(int amountToman);
}
