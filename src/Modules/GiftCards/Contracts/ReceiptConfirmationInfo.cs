namespace GiftCardSystem.GiftCards.Contracts;

public sealed record ReceiptConfirmationInfo(DateTimeOffset ConfirmedAt, int AwardedPoints);
