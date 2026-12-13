using GiftCardSystem.Api.Application.Orders;
using GiftCardSystem.Api.Endpoints.Payments;

namespace GiftCardSystem.Api.Endpoints.Orders;

internal static class OrderEndpointMappings
{
    public static OrderResponse ToResponse(this TrackedOrder tracked)
    {
        var order = tracked.Order;
        return new(order.OrderId, order.CartId, order.Status.ToString(), order.CardTotal, order.Fee, order.Points,
            order.Discount, order.PayableAmount,
            order.Items.Select(item => new OrderItemResponse(item.Amount, item.Quantity)).ToArray(),
            tracked.PaymentAttempts.Select(attempt => attempt.ToResponse()).ToArray());
    }
}
