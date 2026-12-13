using System.Security.Claims;
using GiftCardSystem.Api.Application.Orders;
using GiftCardSystem.Api.Endpoints.Common;

namespace GiftCardSystem.Api.Endpoints.Orders;

internal static class OrderEndpoints
{
    public static void MapOrderEndpoints(this WebApplication app)
    {
        var orders = app.MapGroup("/api/orders").RequireAuthorization().WithTags("Orders");
        orders.MapGet("", ListAsync).Produces<OrderResponse[]>(200).ProducesErrors(401, 500);
        orders.MapGet("/{orderId:guid}", ReadAsync).WithName("ReadOrder")
            .Produces<OrderResponse>(200).ProducesErrors(401, 404, 500);
        orders.MapPost("/{orderId:guid}/issuance", IssueAsync)
            .Produces<IssueOrderResponse>(200).ProducesErrors(401, 404, 409, 500);
        orders.MapPost("/{orderId:guid}/receipt-confirmation", ConfirmReceiptAsync)
            .Produces<ConfirmReceiptResponse>(200).ProducesErrors(401, 404, 409, 500);
    }

    private static async Task<IResult> ConfirmReceiptAsync(Guid orderId, ClaimsPrincipal actor,
        ConfirmOrderReceipt confirm, CancellationToken cancellationToken)
    {
        var result = await confirm.ExecuteAsync(actor.GetUserId(), orderId, cancellationToken);
        if (result is null)
        {
            return ApiErrors.Result(404, "OrderNotFound", "The order was not found.");
        }

        return result.Receipt is { } receipt
            ? Results.Ok(result.ToResponse(orderId, receipt))
            : ApiErrors.Result(409, "OrderNotIssued", "Gift Cards must be issued before confirming receipt.");
    }

    private static async Task<IResult> ListAsync(ClaimsPrincipal actor, TrackOrders tracking, CancellationToken cancellationToken)
    {
        var orders = await tracking.ListAsync(actor.GetUserId(), cancellationToken);
        return Results.Ok(orders.Select(order => order.ToResponse()).ToArray());
    }

    private static async Task<IResult> ReadAsync(Guid orderId, ClaimsPrincipal actor,
        TrackOrders tracking, HttpContext http, CancellationToken cancellationToken)
    {
        var order = await tracking.FindAsync(actor.GetUserId(), orderId, cancellationToken);
        if (order is null)
        {
            return ApiErrors.Result(404, "OrderNotFound", "The order was not found.");
        }

        http.Response.Headers.CacheControl = "no-store";
        return Results.Ok(order.ToResponse());
    }

    private static async Task<IResult> IssueAsync(Guid orderId, ClaimsPrincipal actor,
        IssueOrderGiftCards issue, HttpContext http, CancellationToken cancellationToken)
    {
        var result = await issue.ExecuteAsync(actor.GetUserId(), orderId, cancellationToken);
        if (result is null)
        {
            return ApiErrors.Result(404, "OrderNotFound", "The order was not found.");
        }

        if (result.Issuance is not { } issuance)
        {
            return ApiErrors.Result(409, "OrderNotPaid", "The order must be paid before issuing Gift Cards.");
        }

        http.Response.Headers.CacheControl = "no-store";
        return Results.Ok(result.ToResponse(issuance));
    }
}
