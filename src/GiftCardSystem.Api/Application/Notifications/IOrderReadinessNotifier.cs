namespace GiftCardSystem.Api.Application.Notifications;

public interface IOrderReadinessNotifier
{
    void Send(OrderReadinessMessage message);
}
