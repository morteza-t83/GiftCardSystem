namespace GiftCardSystem.Catalog.Contracts;

public sealed record GiftCardCatalogInfo(
    IReadOnlyList<int> PresetAmounts,
    int Minimum,
    int Maximum,
    int Increment);
