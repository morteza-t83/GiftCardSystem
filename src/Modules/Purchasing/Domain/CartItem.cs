namespace GiftCardSystem.Purchasing.Domain;

internal sealed record CartItem(Guid ItemId, int Amount, int Quantity);
