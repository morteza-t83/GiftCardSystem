using GiftCardSystem.Api.Infrastructure.Notifications;
using GiftCardSystem.Identity.Contracts;

namespace GiftCardSystem.Api.Application.Workflows;

public sealed class NotifyOrderReady(
    IUserAccounts users, IOrderReadinessNotifier notifier, ILogger<NotifyOrderReady> logger)
{
    public async Task ExecuteAsync(Guid userId, Guid orderId)
    {
        try
        {
            if ((await users.FindAsync(userId))?.Email is { } email)
            {
                notifier.Send(email, $"/api/orders/{orderId}");
            }
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not simulate the readiness notification for order {OrderId}.", orderId);
        }
    }
}
