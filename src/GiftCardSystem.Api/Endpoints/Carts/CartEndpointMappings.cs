using System.Security.Claims;
using GiftCardSystem.Api.Application.Carts;
using GiftCardSystem.Api.Application.Checkout;
using GiftCardSystem.Api.Endpoints.Common;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Endpoints.Carts;

internal static class CartEndpointMappings
{
    public static CheckoutResponse ToResponse(this CheckoutResult result, string recoveryPath)
    {
        var order = result.Order!;
        var attempt = result.Attempt!;
        return new(order.OrderId, attempt.PaymentAttemptId, order.Status,
            attempt.Status, attempt.Amount, recoveryPath);
    }

    public static CheckoutCommand ToCommand(this CheckoutRequest request, ClaimsPrincipal actor, Guid cartId) =>
        new(actor.GetUserId(), cartId, request.Points);

    public static QuoteCartCommand ToCommand(this QuoteCartRequest request, ClaimsPrincipal actor, Guid cartId) =>
        new(actor.GetUserId(), cartId, request.Points);

    public static AddCartItemCommand ToCommand(this AddCartItemRequest request, ClaimsPrincipal actor, Guid cartId) =>
        new(actor.GetUserId(), cartId, request.Amount, request.Quantity);

    public static SetCartItemQuantityCommand ToCommand(
        this SetCartItemQuantityRequest request, ClaimsPrincipal actor, Guid cartId, Guid itemId) =>
        new(actor.GetUserId(), cartId, itemId, request.Quantity);

    public static RemoveCartItemCommand ToRemoveItemCommand(this ClaimsPrincipal actor, Guid cartId, Guid itemId) =>
        new(actor.GetUserId(), cartId, itemId);

    public static IResult ToHttpResult(this CartError error) => error switch
    {
        CartError.CartEmpty => ApiErrors.Result(409, nameof(CartError.CartEmpty), "The cart must contain items before Checkout."),
        CartError.CartNotFound => ApiErrors.Result(404, nameof(CartError.CartNotFound), "The cart was not found."),
        CartError.CartItemNotFound => ApiErrors.Result(404, nameof(CartError.CartItemNotFound), "The cart item was not found."),
        CartError.CartPaymentInProgress => ApiErrors.Result(409, nameof(CartError.CartPaymentInProgress), "The cart cannot be edited during payment."),
        CartError.InvalidGiftCardAmount => ApiErrors.Result(400, nameof(CartError.InvalidGiftCardAmount), "The Gift Card Amount is invalid."),
        CartError.InvalidQuantity => ApiErrors.Result(400, nameof(CartError.InvalidQuantity), "Quantity must be a positive whole number."),
        CartError.CartQuantityLimitExceeded => ApiErrors.Result(400, nameof(CartError.CartQuantityLimitExceeded), "The total quantity exceeds the cart limit."),
        CartError.DiscountCapExceeded => ApiErrors.Result(400, nameof(CartError.DiscountCapExceeded), "The Loyalty Discount exceeds 50% of the card total plus fees."),
        _ => throw new ArgumentOutOfRangeException(nameof(error))
    };
}
