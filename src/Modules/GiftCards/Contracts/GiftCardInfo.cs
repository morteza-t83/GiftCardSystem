namespace GiftCardSystem.GiftCards.Contracts;

public sealed record GiftCardInfo(Guid Code, long Amount, DateTimeOffset IssuedAt,
    DateTimeOffset ExpiresAt, GiftCardStatus Status);
