using GiftCardSystem.Payments.Contracts;

namespace GiftCardSystem.Api.Endpoints.Payments;

internal sealed record SimulatedOutcomeResponse(Guid PaymentAttemptId, PaymentStatus PaymentStatus);
