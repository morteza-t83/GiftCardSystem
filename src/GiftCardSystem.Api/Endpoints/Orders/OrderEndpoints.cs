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
    }

    private static async Task<IResult> ListAsync(ClaimsPrincipal actor, TrackOrders tracking, CancellationToken cancellationToken)
    {
        var orders = await tracking.ListAsync(actor.GetUserId(), cancellationToken);
        return Results.Ok(orders.Select(order => order.ToResponse()).ToArray());
    }

    private static async Task<IResult> ReadAsync(Guid orderId, ClaimsPrincipal actor,
        TrackOrders tracking, CancellationToken cancellationToken)
    {
        var order = await tracking.FindAsync(actor.GetUserId(), orderId, cancellationToken);
        return order is null
            ? ApiErrors.Result(404, "OrderNotFound", "The order was not found.")
            : Results.Ok(order.ToResponse());
    }
}
