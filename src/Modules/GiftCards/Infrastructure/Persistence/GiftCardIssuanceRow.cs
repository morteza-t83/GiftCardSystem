namespace GiftCardSystem.GiftCards.Infrastructure.Persistence;

internal sealed class GiftCardIssuanceRow
{
    public Guid OrderId { get; set; }
    public DateTimeOffset IssuedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? ConfirmedAt { get; set; }
    public int AwardedPoints { get; set; }
    public List<GiftCardRow> Cards { get; set; } = [];
}
