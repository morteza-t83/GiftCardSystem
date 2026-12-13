using System.Security.Claims;
using GiftCardSystem.Api.Application.Orders;
using GiftCardSystem.Api.Application.Payments;
using GiftCardSystem.Api.Endpoints.Common;
using GiftCardSystem.Payments.Contracts;

namespace GiftCardSystem.Api.Endpoints.Payments;

internal static class PaymentAttemptEndpoints
{
    public const string ReconcileRoute = "ReconcilePaymentAttempt";

    public static void MapPaymentAttemptEndpoints(this WebApplication app)
    {
        var attempts = app.MapGroup("/api/payment-attempts").RequireAuthorization().WithTags("Payment Attempts");
        attempts.MapGet("/{attemptId:guid}", ReadAsync).Produces<PaymentAttemptResponse>(200).ProducesErrors(401, 404, 500);
        attempts.MapPost("/{attemptId:guid}/reconcile", ReconcileAsync).WithName(ReconcileRoute)
            .Produces<ReconciliationResponse>(200).ProducesErrors(401, 404, 500);

        var simulation = app.MapGroup("/api/simulation/payment-attempts").RequireAuthorization().WithTags("Payment Simulation");
        simulation.MapPost("/{attemptId:guid}/result", SelectOutcomeAsync)
            .ValidateRequest<SimulatedOutcomeRequest>(SimulatedOutcomeRequestValidator.Validate)
            .Produces<SimulatedOutcomeResponse>(200).ProducesErrors(400, 401, 404, 409, 415, 500);
    }

    private static async Task<IResult> ReadAsync(Guid attemptId, ClaimsPrincipal actor,
        TrackOrders tracking, CancellationToken cancellationToken) =>
        ToResult(await tracking.FindAttemptAsync(actor.GetUserId(), attemptId, cancellationToken));

    private static async Task<IResult> ReconcileAsync(Guid attemptId, ClaimsPrincipal actor,
        ReconcilePaymentAttempt reconcile, CancellationToken cancellationToken)
    {
        var result = await reconcile.ExecuteAsync(actor.GetUserId(), attemptId, cancellationToken);
        return result is null ? AttemptNotFound() : Results.Ok(result.ToResponse());
    }

    private static IResult ToResult(PaymentAttemptInfo? attempt) =>
        attempt is null
            ? AttemptNotFound()
            : Results.Ok(attempt.ToResponse());

    private static async Task<IResult> SelectOutcomeAsync(Guid attemptId, SimulatedOutcomeRequest request,
        ClaimsPrincipal actor, SelectPaymentOutcome selectOutcome, CancellationToken cancellationToken)
    {
        var selection = await selectOutcome.ExecuteAsync(request.ToCommand(actor, attemptId), cancellationToken);
        return selection switch
        {
            null => AttemptNotFound(),
            { Conflicts: true } => ApiErrors.Result(409, "PaymentOutcomeConflict", "A different payment outcome has already been selected."),
            _ => Results.Ok(selection.Payment.ToResponse())
        };
    }

    private static IResult AttemptNotFound() =>
        ApiErrors.Result(404, "PaymentAttemptNotFound", "The payment attempt was not found.");
}
