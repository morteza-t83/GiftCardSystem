using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Endpoints.Carts;

internal static class CartItemRequestValidators
{
    public static IResult? ValidateAdd(AddCartItemRequest request) => ValidateQuantity(request.Quantity);

    public static IResult? ValidateSetQuantity(SetCartItemQuantityRequest request) => ValidateQuantity(request.Quantity);

    private static IResult? ValidateQuantity(int quantity) =>
        quantity > 0 ? null : CartError.InvalidQuantity.ToHttpResult();
}
