namespace GiftCardSystem.Identity.Contracts;

public sealed record SetNotificationEmailCommand(Guid UserId, string? Email);
