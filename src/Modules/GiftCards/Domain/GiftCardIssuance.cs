namespace GiftCardSystem.GiftCards.Domain;

internal sealed class GiftCardIssuance(Guid orderId, DateTimeOffset issuedAt, DateTimeOffset expiresAt,
    IEnumerable<GiftCard> cards, ReceiptConfirmation? receipt = null)
{
    public Guid OrderId { get; } = orderId;
    public DateTimeOffset IssuedAt { get; } = issuedAt;
    public DateTimeOffset ExpiresAt { get; } = expiresAt;
    public IReadOnlyList<GiftCard> Cards { get; } = Array.AsReadOnly(cards.ToArray());
    public ReceiptConfirmation? Receipt { get; private set; } = receipt;

    public static GiftCardIssuance Issue(Guid orderId, IEnumerable<(long Amount, int Quantity)> items, DateTimeOffset issuedAt)
    {
        var codes = new HashSet<Guid>();
        var cards = new List<GiftCard>();
        foreach (var (amount, quantity) in items)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
            for (var unit = 0; unit < quantity; unit++)
            {
                Guid code;
                do
                {
                    code = Guid.NewGuid();
                }
                while (!codes.Add(code));

                cards.Add(new(code, amount));
            }
        }

        if (cards.Count == 0)
        {
            throw new InvalidOperationException("Issuance requires at least one purchased Gift Card.");
        }

        return new(orderId, issuedAt, GiftCardValidity.ExpirationOf(issuedAt), cards);
    }

    public bool ConfirmReceipt(int awardedPoints, DateTimeOffset confirmedAt)
    {
        if (Receipt is not null)
        {
            return false;
        }

        ArgumentOutOfRangeException.ThrowIfNegative(awardedPoints);
        Receipt = new(confirmedAt, awardedPoints);
        return true;
    }
}
