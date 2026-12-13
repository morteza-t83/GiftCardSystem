using GiftCardSystem.Api.Application.Orders;
using GiftCardSystem.Payments.Contracts;

namespace GiftCardSystem.Api.Application.Payments;

internal sealed class SelectPaymentOutcome(TrackOrders tracking, IPaymentSimulator simulator)
{
    public async Task<SimulatedOutcomeSelection?> ExecuteAsync(
        SelectPaymentOutcomeCommand command, CancellationToken cancellationToken)
    {
        var attempt = await tracking.FindAttemptAsync(command.UserId, command.AttemptId, cancellationToken);
        if (attempt is null)
        {
            return null;
        }

        await simulator.StartAsync(new(attempt.PaymentAttemptId, attempt.Amount), cancellationToken);
        return await simulator.SelectOutcomeAsync(attempt.PaymentAttemptId, command.Outcome, cancellationToken);
    }
}
