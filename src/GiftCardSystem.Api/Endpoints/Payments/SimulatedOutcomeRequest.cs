using GiftCardSystem.Payments.Contracts;

namespace GiftCardSystem.Api.Endpoints.Payments;

internal sealed record SimulatedOutcomeRequest(PaymentStatus Outcome);
