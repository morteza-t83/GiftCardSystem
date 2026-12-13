namespace GiftCardSystem.Payments.Contracts;

public sealed record PayableOrder(Guid OrderId, long PayableAmount);
