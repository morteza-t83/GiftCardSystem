using GiftCardSystem.Payments.Contracts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Endpoints.Carts;

internal sealed record CheckoutResponse(Guid OrderId, Guid PaymentAttemptId, OrderStatus OrderStatus,
    PaymentStatus PaymentStatus, long PayableAmount, string RecoveryPath);
