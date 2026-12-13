namespace GiftCardSystem.Purchasing.Contracts;

public sealed record CartChangeResult(CartError? Error = null, CartItemInfo? Item = null);
