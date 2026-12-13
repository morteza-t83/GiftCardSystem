namespace GiftCardSystem.Api.Endpoints.Payments;

internal sealed record PaymentAttemptResponse(Guid PaymentAttemptId, Guid OrderId, string PaymentStatus, long Amount);
