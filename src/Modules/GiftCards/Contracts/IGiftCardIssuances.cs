namespace GiftCardSystem.GiftCards.Contracts;

public interface IGiftCardIssuances
{
    Task<GiftCardIssuanceInfo?> FindAsync(Guid orderId, CancellationToken cancellationToken);
    Task<ReceiptConfirmationResult> ConfirmReceiptAsync(Guid orderId, int awardedPoints,
        CancellationToken cancellationToken);
    Task<GiftCardIssuanceResult> IssueAsync(Guid orderId, IReadOnlyList<PurchasedCardItem> items,
        CancellationToken cancellationToken);
}
