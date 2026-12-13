namespace GiftCardSystem.GiftCards.Contracts;

public interface IGiftCardIssuances
{
    Task<GiftCardIssuanceInfo?> FindAsync(Guid orderId, CancellationToken cancellationToken);
    Task<GiftCardIssuanceInfo> IssueAsync(Guid orderId, IReadOnlyList<PurchasedCardItem> items,
        CancellationToken cancellationToken);
}
