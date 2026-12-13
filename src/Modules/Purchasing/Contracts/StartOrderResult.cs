namespace GiftCardSystem.Purchasing.Contracts;

public sealed record StartOrderResult(CartError? Error = null, OrderInfo? Order = null);
