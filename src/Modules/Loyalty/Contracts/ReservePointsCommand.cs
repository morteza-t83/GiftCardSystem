namespace GiftCardSystem.Loyalty.Contracts;

public sealed record ReservePointsCommand(Guid UserId, Guid PaymentAttemptId, int Points);
