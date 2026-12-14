using System.Security.Claims;
using GiftCardSystem.Api.Application.Carts;
using GiftCardSystem.Api.Application.Checkout;
using GiftCardSystem.Api.Endpoints.Common;
using GiftCardSystem.Api.Endpoints.Payments;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Endpoints.Carts;

internal static class CartEndpoints
{
    public static void MapCartEndpoints(this WebApplication app)
    {
        var carts = app.MapGroup("/api/carts").RequireAuthorization().WithTags("Carts");
        carts.MapPost("", CreateAsync).Produces<CartInfo>(201).ProducesErrors(401, 500);
        carts.MapGet("", ListAsync).Produces<CartInfo[]>(200).ProducesErrors(401, 500);
        carts.MapGet("/{cartId:guid}", ReadAsync).WithName("ReadCart")
            .Produces<CartInfo>(200).ProducesErrors(401, 404, 500);
        carts.MapPost("/{cartId:guid}/checkout", CheckoutAsync)
            .ValidateRequest<CheckoutRequest>(CheckoutRequestValidator.Validate)
            .Produces<CheckoutResponse>(201).Produces<CheckoutResponse>(202).ProducesErrors(400, 401, 404, 409, 415, 500);
        carts.MapPost("/{cartId:guid}/quote", QuoteAsync)
            .ValidateRequest<QuoteCartRequest>(QuoteCartRequestValidator.Validate)
            .Produces<CartQuoteInfo>(200).ProducesErrors(400, 401, 404, 415, 500);
        carts.MapPost("/{cartId:guid}/items", AddItemAsync)
            .ValidateRequest<AddCartItemRequest>(CartItemRequestValidators.ValidateAddAsync)
            .Produces<CartItemInfo>(200).ProducesErrors(400, 401, 404, 409, 415, 500);
        carts.MapPut("/{cartId:guid}/items/{itemId:guid}", SetItemQuantityAsync)
            .ValidateRequest<SetCartItemQuantityRequest>(CartItemRequestValidators.ValidateSetQuantityAsync)
            .Produces(204).ProducesErrors(400, 401, 404, 409, 415, 500);
        carts.MapDelete("/{cartId:guid}/items/{itemId:guid}", RemoveItemAsync)
            .Produces(204).ProducesErrors(401, 404, 409, 500);
    }

    private static async Task<IResult> CreateAsync(ClaimsPrincipal actor, ICarts carts, CancellationToken cancellationToken)
    {
        var cart = await carts.CreateAsync(actor.GetUserId(), cancellationToken);
        return Results.CreatedAtRoute("ReadCart", new { cart.CartId }, cart);
    }

    private static async Task<IResult> ListAsync(ClaimsPrincipal actor, ICarts carts, CancellationToken cancellationToken) =>
        Results.Ok(await carts.ListAsync(actor.GetUserId(), cancellationToken));

    private static async Task<IResult> ReadAsync(Guid cartId, ClaimsPrincipal actor, ICarts carts, CancellationToken cancellationToken)
    {
        var cart = await carts.FindAsync(actor.GetUserId(), cartId, cancellationToken);
        return cart is null ? CartError.CartNotFound.ToHttpResult() : Results.Ok(cart);
    }

    private static async Task<IResult> AddItemAsync(Guid cartId, AddCartItemRequest request,
        ClaimsPrincipal actor, AddCartItem addItem, CancellationToken cancellationToken)
    {
        var result = await addItem.ExecuteAsync(request.ToCommand(actor, cartId), cancellationToken);
        return result.Error is { } error ? error.ToHttpResult() : Results.Ok(result.Item);
    }

    private static async Task<IResult> CheckoutAsync(Guid cartId, CheckoutRequest request, ClaimsPrincipal actor,
        StartCheckout checkout, LinkGenerator links, HttpContext context, CancellationToken cancellationToken)
    {
        var result = await checkout.ExecuteAsync(request.ToCommand(actor, cartId), cancellationToken);
        if (result.Error is { } error)
        {
            return error.ToHttpResult();
        }

        if (result.InsufficientPoints)
        {
            return ApiErrors.Result(409, "InsufficientPoints", "Not enough available points.");
        }

        var recoveryPath = links.GetPathByName(context, PaymentAttemptEndpoints.ReconcileRoute,
            new { attemptId = result.Attempt!.PaymentAttemptId })!;
        var response = result.ToResponse(recoveryPath);
        return result.StartAvailable
            ? Results.CreatedAtRoute("ReadOrder", new { response.OrderId }, response)
            : Results.Accepted(recoveryPath, response);
    }

    private static async Task<IResult> QuoteAsync(Guid cartId, QuoteCartRequest request,
        ClaimsPrincipal actor, QuoteCart quoteCart, CancellationToken cancellationToken)
    {
        var (pricing, insufficientPoints) = await quoteCart.ExecuteAsync(request.ToCommand(actor, cartId), cancellationToken);
        return (pricing.Error, insufficientPoints) switch
        {
            ({ } error, _) => error.ToHttpResult(),
            (_, true) => ApiErrors.Result(400, "InsufficientPoints", "Not enough available points."),
            _ => Results.Ok(pricing.Quote)
        };
    }

    private static async Task<IResult> SetItemQuantityAsync(Guid cartId, Guid itemId,
        SetCartItemQuantityRequest request, ClaimsPrincipal actor, ICarts carts, CancellationToken cancellationToken)
    {
        var result = await carts.SetItemQuantityAsync(request.ToCommand(actor, cartId, itemId), cancellationToken);
        return result.Error is { } error ? error.ToHttpResult() : Results.NoContent();
    }

    private static async Task<IResult> RemoveItemAsync(Guid cartId, Guid itemId,
        ClaimsPrincipal actor, ICarts carts, CancellationToken cancellationToken)
    {
        var result = await carts.RemoveItemAsync(actor.ToRemoveItemCommand(cartId, itemId), cancellationToken);
        return result.Error is { } error ? error.ToHttpResult() : Results.NoContent();
    }
}
