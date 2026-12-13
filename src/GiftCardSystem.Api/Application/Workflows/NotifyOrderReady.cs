using GiftCardSystem.Api.Application.Notifications;
using GiftCardSystem.Identity.Contracts;

namespace GiftCardSystem.Api.Application.Workflows;

public sealed class NotifyOrderReady(
    IUserAccounts users, IOrderReadinessNotifier notifier, ILogger<NotifyOrderReady> logger)
{
    public async Task ExecuteAsync(OrderReadinessNotification notification)
    {
        try
        {
            if ((await users.FindAsync(notification.UserId))?.Email is { } email)
            {
                notifier.Send(new(email, $"/api/orders/{notification.OrderId}"));
            }
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not simulate the readiness notification for order {OrderId}.",
                notification.OrderId);
        }
    }
}
