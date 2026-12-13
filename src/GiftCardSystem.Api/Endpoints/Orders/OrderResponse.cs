using System.Text.Json.Serialization;
using GiftCardSystem.Api.Endpoints.Payments;
using GiftCardSystem.GiftCards.Contracts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Endpoints.Orders;

internal sealed record OrderResponse(Guid OrderId, Guid CartId, OrderStatus OrderStatus, long CardTotal, long Fee,
    int Points, long Discount, long PayableAmount, IReadOnlyList<OrderItemResponse> Items,
    IReadOnlyList<PaymentAttemptResponse> PaymentAttempts,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GiftCardIssuanceInfo? Issuance = null);
