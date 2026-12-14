namespace GiftCardSystem.GiftCards.Domain;

internal sealed record ReceiptConfirmation(DateTimeOffset ConfirmedAt, int AwardedPoints);
