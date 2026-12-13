namespace GiftCardSystem.Api.Application.Notifications;

public sealed record OrderReadinessNotification(Guid UserId, Guid OrderId);
