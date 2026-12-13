namespace GiftCardSystem.Purchasing.Contracts;

public sealed record PriceCartCommand(Guid UserId, Guid CartId, long Discount);
