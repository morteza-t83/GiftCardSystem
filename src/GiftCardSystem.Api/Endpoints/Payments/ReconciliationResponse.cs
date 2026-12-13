using GiftCardSystem.Payments.Contracts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Endpoints.Payments;

internal sealed record ReconciliationResponse(
    Guid PaymentAttemptId, Guid OrderId, PaymentStatus PaymentStatus, long Amount, OrderStatus OrderStatus,
    bool CardsIssued, bool CanRetryIssuance);
