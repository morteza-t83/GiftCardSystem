namespace GiftCardSystem.Purchasing.Contracts;

public sealed record CartQuoteResult(CartError? Error = null, CartQuoteInfo? Quote = null);
