namespace GiftCardSystem.Api.Endpoints.Carts;

internal sealed record CheckoutResponse(Guid OrderId, Guid PaymentAttemptId, string OrderStatus,
    string PaymentStatus, long PayableAmount, string RecoveryPath);
