namespace GiftCardSystem.Api.Application.Workflows;

public sealed record OrderReadinessNotification(Guid UserId, Guid OrderId);
