namespace GiftCardSystem.Payments.Contracts;

public sealed record PaymentAttemptInfo(Guid PaymentAttemptId, Guid OrderId, long Amount, PaymentStatus Status);
