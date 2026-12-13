namespace GiftCardSystem.Purchasing.Contracts;

public sealed record StartOrderCommand(Guid UserId, Guid CartId, int Points, long Discount);
