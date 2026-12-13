namespace GiftCardSystem.Api.Infrastructure.Notifications;

public interface IOrderReadinessNotifier
{
    void Send(string email, string orderLink);
}

internal sealed class DevelopmentOrderReadinessNotifier(
    IHostEnvironment environment, ILogger<DevelopmentOrderReadinessNotifier> logger) : IOrderReadinessNotifier
{
    public void Send(string email, string orderLink)
    {
        if (environment.IsDevelopment())
        {
            logger.LogInformation("Order readiness notification for {Email}. View order at {OrderLink}.", email, orderLink);
        }
    }
}
