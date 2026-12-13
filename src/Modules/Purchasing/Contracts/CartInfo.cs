namespace GiftCardSystem.Purchasing.Contracts;

public sealed record CartInfo(Guid CartId, bool CanEdit, IReadOnlyList<CartItemInfo> Items);
