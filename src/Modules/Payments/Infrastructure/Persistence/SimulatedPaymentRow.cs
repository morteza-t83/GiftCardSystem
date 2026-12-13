using GiftCardSystem.Payments.Contracts;

namespace GiftCardSystem.Payments.Infrastructure.Persistence;

internal sealed class SimulatedPaymentRow
{
    public Guid PaymentAttemptId { get; init; }
    public long Amount { get; init; }
    public PaymentStatus Status { get; init; }
}
