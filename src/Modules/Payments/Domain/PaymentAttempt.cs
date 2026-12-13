using GiftCardSystem.Payments.Contracts;

namespace GiftCardSystem.Payments.Domain;

internal sealed record PaymentAttempt(Guid PaymentAttemptId, Guid OrderId, long Amount, PaymentStatus Status);
