namespace GiftCardSystem.Purchasing.Contracts;

public sealed record AddCartItemCommand(Guid UserId, Guid CartId, int Amount, int Quantity);
