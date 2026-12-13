namespace GiftCardSystem.Payments.Contracts;

public interface IPaymentAttempts
{
    Task<PaymentAttemptInfo> CreateAsync(PayableOrder order, CancellationToken cancellationToken);
    Task<PaymentAttemptInfo?> FindAsync(Guid attemptId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PaymentAttemptInfo>> ListAsync(Guid[] orderIds, CancellationToken cancellationToken);
    Task<(PaymentAttemptInfo Attempt, bool Applied)> ApplyOutcomeAsync(
        PaymentAttemptInfo attempt, PaymentStatus outcome, CancellationToken cancellationToken);
}
