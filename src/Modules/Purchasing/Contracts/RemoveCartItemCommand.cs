namespace GiftCardSystem.Purchasing.Contracts;

public sealed record RemoveCartItemCommand(Guid UserId, Guid CartId, Guid ItemId);
