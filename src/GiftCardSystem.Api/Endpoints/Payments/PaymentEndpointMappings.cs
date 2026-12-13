using GiftCardSystem.Payments.Contracts;

namespace GiftCardSystem.Api.Endpoints.Payments;

internal static class PaymentEndpointMappings
{
    public static PaymentAttemptResponse ToResponse(this PaymentAttemptInfo attempt) =>
        new(attempt.PaymentAttemptId, attempt.OrderId, attempt.Status.ToString(), attempt.Amount);
}
