namespace GiftCardSystem.GiftCards.Contracts;

public sealed record GiftCardIssuanceInfo(Guid OrderId, IReadOnlyList<GiftCardInfo> Cards);
