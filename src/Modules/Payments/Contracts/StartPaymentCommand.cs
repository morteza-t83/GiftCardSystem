namespace GiftCardSystem.Payments.Contracts;

public sealed record StartPaymentCommand(Guid PaymentAttemptId, long Amount);
