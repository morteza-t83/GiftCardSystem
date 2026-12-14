using System.Security.Claims;
using GiftCardSystem.Api.Application.Carts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Endpoints.Carts;

internal static class CartItemRequestValidators
{
    public static async ValueTask<IResult?> ValidateAddAsync(AddCartItemRequest request, EndpointFilterInvocationContext context)
    {
        if (request.Quantity > 0)
        {
            return null;
        }

        var http = context.HttpContext;
        var addItem = http.RequestServices.GetRequiredService<AddCartItem>();
        var command = request.ToCommand(context.Arguments.OfType<ClaimsPrincipal>().Single(), context.GetArgument<Guid>(0));
        var error = await addItem.CheckAsync(command, http.RequestAborted);
        return (error ?? CartError.InvalidQuantity).ToHttpResult();
    }

    public static async ValueTask<IResult?> ValidateSetQuantityAsync(SetCartItemQuantityRequest request,
        EndpointFilterInvocationContext context)
    {
        if (request.Quantity > 0)
        {
            return null;
        }

        var http = context.HttpContext;
        var carts = http.RequestServices.GetRequiredService<ICarts>();
        var command = request.ToCommand(context.Arguments.OfType<ClaimsPrincipal>().Single(),
            context.GetArgument<Guid>(0), context.GetArgument<Guid>(1));
        var error = await carts.CheckSetItemQuantityAsync(command, http.RequestAborted);
        return (error ?? CartError.InvalidQuantity).ToHttpResult();
    }
}
