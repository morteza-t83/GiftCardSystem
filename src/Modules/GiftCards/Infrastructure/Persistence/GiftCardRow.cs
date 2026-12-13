namespace GiftCardSystem.GiftCards.Infrastructure.Persistence;

internal sealed class GiftCardRow
{
    public Guid Code { get; set; }
    public Guid OrderId { get; set; }
    public long Amount { get; set; }
}
