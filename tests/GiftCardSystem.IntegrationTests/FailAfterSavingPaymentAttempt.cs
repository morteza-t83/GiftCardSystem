using GiftCardSystem.Payments.Contracts;

namespace GiftCardSystem.IntegrationTests;

internal sealed class FailAfterSavingPaymentAttempt(IPaymentAttempts attempts) : IPaymentAttempts
{
    public PaymentAttemptInfo? SavedAttempt { get; private set; }

    public async Task<PaymentAttemptInfo> CreateAsync(PayableOrder order, CancellationToken cancellationToken)
    {
        SavedAttempt = await attempts.CreateAsync(order, cancellationToken);
        throw new InvalidOperationException("Injected failure after saving the payment attempt.");
    }

    public Task<PaymentAttemptInfo?> FindAsync(Guid attemptId, CancellationToken cancellationToken) =>
        attempts.FindAsync(attemptId, cancellationToken);

    public Task<IReadOnlyList<PaymentAttemptInfo>> ListAsync(Guid[] orderIds, CancellationToken cancellationToken) =>
        attempts.ListAsync(orderIds, cancellationToken);

    public Task<(PaymentAttemptInfo Attempt, bool Applied)> ApplyOutcomeAsync(
        PaymentAttemptInfo attempt, PaymentStatus outcome, CancellationToken cancellationToken) =>
        attempts.ApplyOutcomeAsync(attempt, outcome, cancellationToken);
}
