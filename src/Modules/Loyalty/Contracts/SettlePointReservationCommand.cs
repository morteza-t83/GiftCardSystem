namespace GiftCardSystem.Loyalty.Contracts;

public sealed record SettlePointReservationCommand(Guid UserId, Guid PaymentAttemptId, bool Succeeded);
