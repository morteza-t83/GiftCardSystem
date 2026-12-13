namespace GiftCardSystem.Purchasing.Contracts;

public sealed record CartItemInfo(Guid ItemId, int Amount, int Quantity);
