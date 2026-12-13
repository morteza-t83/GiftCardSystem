using GiftCardSystem.GiftCards.Contracts;

namespace GiftCardSystem.GiftCards.Domain;

internal static class GiftCardValidity
{
    public static DateTimeOffset ExpirationOf(DateTimeOffset issuedAt) => issuedAt.AddYears(1);

    public static GiftCardStatus StatusAt(DateTimeOffset expiresAt, DateTimeOffset now) =>
        now < expiresAt ? GiftCardStatus.Active : GiftCardStatus.Expired;
}
