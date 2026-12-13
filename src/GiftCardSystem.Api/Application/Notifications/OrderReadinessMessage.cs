namespace GiftCardSystem.Api.Application.Notifications;

public sealed record OrderReadinessMessage(string Email, string OrderLink);
