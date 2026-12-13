using GiftCardSystem.Payments.Contracts;

namespace GiftCardSystem.Api.Application.Payments;

internal sealed class RecoverPaymentStart(IPaymentSimulator simulator, ILogger<RecoverPaymentStart> logger)
{
    public async Task<bool> TryStartAsync(PaymentAttemptInfo attempt, CancellationToken cancellationToken) =>
        await TryStartOrReadAsync(attempt, cancellationToken) is not null;

    public async Task<SimulatedPayment?> TryStartOrReadAsync(PaymentAttemptInfo attempt, CancellationToken cancellationToken)
    {
        try
        {
            return await simulator.StartAsync(new(attempt.PaymentAttemptId, attempt.Amount), cancellationToken);
        }
        catch (PaymentStartUnavailableException error)
        {
            logger.LogWarning(error, "Simulator start response unavailable for attempt {PaymentAttemptId}",
                attempt.PaymentAttemptId);
            return null;
        }
    }
}
