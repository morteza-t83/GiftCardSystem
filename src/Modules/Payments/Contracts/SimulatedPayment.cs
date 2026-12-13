namespace GiftCardSystem.Payments.Contracts;

public sealed record SimulatedPayment(Guid PaymentAttemptId, long Amount, PaymentStatus Status);
