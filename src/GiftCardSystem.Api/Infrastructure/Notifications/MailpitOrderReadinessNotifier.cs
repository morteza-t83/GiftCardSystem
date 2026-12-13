using System.Net;
using System.Net.Mail;
using GiftCardSystem.Api.Application.Notifications;

namespace GiftCardSystem.Api.Infrastructure.Notifications;

internal sealed class MailpitOrderReadinessNotifier(
    IHostEnvironment environment, IConfiguration configuration) : IOrderReadinessNotifier
{
    public void Send(OrderReadinessMessage message)
    {
        if (!environment.IsDevelopment())
        {
            return;
        }

        var mailpit = configuration.GetRequiredSection("Mailpit");
        var host = mailpit["SmtpHost"];
        if (!IPAddress.TryParse(host, out var address) || !IPAddress.IsLoopback(address))
        {
            throw new InvalidOperationException("Mailpit SMTP must use a loopback IP address.");
        }

        var port = mailpit.GetValue<int>("SmtpPort");
        if (port is < 1024 or > 65535)
        {
            throw new InvalidOperationException("Mailpit SMTP must use a port between 1024 and 65535.");
        }

        var orderLink = new Uri(new Uri(mailpit["OrderBaseUrl"]!, UriKind.Absolute), message.OrderLink);
        using var email = new MailMessage(mailpit["FromAddress"]!, message.Email,
            "Your Gift Cards are ready", $"View your Order: {orderLink.AbsoluteUri}");
        using var smtp = new SmtpClient(address.ToString(), port)
        {
            Timeout = 5_000
        };
        smtp.Send(email);
    }
}
