namespace GiftCardSystem.Payments.Infrastructure.Persistence;

internal sealed class OrderPaymentRow
{
    public Guid OrderId { get; init; }
    public List<PaymentAttemptRow> Attempts { get; } = [];
}
