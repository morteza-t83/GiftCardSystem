using GiftCardSystem.Payments.Contracts;

namespace GiftCardSystem.Api.Application.Payments;

internal sealed class RecoverPaymentStart(IPaymentSimulator simulator, ILogger<RecoverPaymentStart> logger)
{
    public async Task<bool> TryStartAsync(PaymentAttemptInfo attempt, CancellationToken cancellationToken)
    {
        try
        {
            await simulator.StartAsync(new(attempt.PaymentAttemptId, attempt.Amount), cancellationToken);
            return true;
        }
        catch (PaymentStartUnavailableException error)
        {
            logger.LogWarning(error, "Simulator start response unavailable for attempt {PaymentAttemptId}",
                attempt.PaymentAttemptId);
            return false;
        }
    }
}
