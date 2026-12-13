namespace GiftCardSystem.Catalog.Contracts;

public sealed record GiftCardCatalogInfo(
    IReadOnlyList<int> PresetAmountsToman,
    int MinimumToman,
    int MaximumToman,
    int IncrementToman);
