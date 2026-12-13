using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Endpoints.Orders;

internal sealed record ConfirmReceiptResponse(Guid OrderId, OrderStatus OrderStatus, DateTimeOffset ConfirmedAt,
    int AwardedPoints);
