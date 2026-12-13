namespace GiftCardSystem.Purchasing.Contracts;

public sealed record SetCartItemQuantityCommand(Guid UserId, Guid CartId, Guid ItemId, int Quantity);
