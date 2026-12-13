using GiftCardSystem.Api.Application.Notifications;

namespace GiftCardSystem.Api.Infrastructure.Notifications;

internal sealed class DevelopmentOrderReadinessNotifier(
    IHostEnvironment environment, ILogger<DevelopmentOrderReadinessNotifier> logger) : IOrderReadinessNotifier
{
    public void Send(OrderReadinessMessage message)
    {
        if (environment.IsDevelopment())
        {
            logger.LogInformation("Order readiness notification for {Email}. View order at {OrderLink}.",
                message.Email, message.OrderLink);
        }
    }
}
