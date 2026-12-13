using GiftCardSystem.Payments.Contracts;

namespace GiftCardSystem.Api.Endpoints.Payments;

internal sealed record PaymentAttemptResponse(Guid PaymentAttemptId, Guid OrderId, PaymentStatus PaymentStatus, long Amount);
