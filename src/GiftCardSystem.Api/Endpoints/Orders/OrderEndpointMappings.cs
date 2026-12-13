using GiftCardSystem.Api.Application.Orders;
using GiftCardSystem.Api.Endpoints.Payments;
using GiftCardSystem.GiftCards.Contracts;

namespace GiftCardSystem.Api.Endpoints.Orders;

internal static class OrderEndpointMappings
{
    public static IssueOrderResponse ToResponse(this OrderIssuanceResult result, GiftCardIssuanceInfo issuance) =>
        new(result.OrderStatus, issuance.ToResponse());

    public static ConfirmReceiptResponse ToResponse(this OrderReceiptResult result, Guid orderId,
        ReceiptConfirmationInfo receipt) => new(orderId, result.OrderStatus, receipt.ConfirmedAt, receipt.AwardedPoints);

    public static OrderResponse ToResponse(this TrackedOrder tracked)
    {
        var order = tracked.Order;
        return new(order.OrderId, order.CartId, order.Status, order.CardTotal, order.Fee, order.Points,
            order.Discount, order.PayableAmount,
            order.Items.Select(item => new OrderItemResponse(item.Amount, item.Quantity)).ToArray(),
            tracked.PaymentAttempts.Select(attempt => attempt.ToResponse()).ToArray(), tracked.Issuance?.ToResponse());
    }

    private static GiftCardIssuanceResponse ToResponse(this GiftCardIssuanceInfo issuance) =>
        new(issuance.OrderId, issuance.Cards, issuance.ReceiptConfirmation);
}
