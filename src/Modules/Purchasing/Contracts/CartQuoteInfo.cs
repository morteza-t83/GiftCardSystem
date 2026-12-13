namespace GiftCardSystem.Purchasing.Contracts;

public sealed record CartQuoteInfo(long CardTotal, long Fee, long Discount, long PayableAmount);
