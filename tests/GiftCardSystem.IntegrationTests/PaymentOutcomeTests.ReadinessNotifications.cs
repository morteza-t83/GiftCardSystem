using System.Net.Http.Json;
using GiftCardSystem.Api.Application.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GiftCardSystem.IntegrationTests;

public sealed partial class PaymentOutcomeTests
{
    [Fact]
    public async Task Reconcile_ShouldNotifyBuyer_WhenCardsAreIssuedAndEmailIsConfigured()
    {
        // Arrange
        const string email = "buyer@example.com";
        var notifier = new RecordingOrderReadinessNotifier();
        using var app = new GiftCardApplication(services =>
            services.Replace(ServiceDescriptor.Singleton<IOrderReadinessNotifier>(notifier)));
        using var buyer = app.CreateClient();
        var (orderId, attemptId) = await PrepareReadinessNotificationAsync(buyer, email);

        // Act
        using var response = await ReconcileAsync(buyer, attemptId);

        // Assert
        response.EnsureSuccessStatusCode();
        Assert.Equal(new OrderReadinessMessage(email, $"/api/orders/{orderId}"), Assert.Single(notifier.Messages));
    }

    [Fact]
    public async Task Reconcile_ShouldSkipNotification_WhenBuyerHasNoConfiguredEmail()
    {
        // Arrange
        var notifier = new RecordingOrderReadinessNotifier();
        using var app = new GiftCardApplication(services =>
            services.Replace(ServiceDescriptor.Singleton<IOrderReadinessNotifier>(notifier)));
        using var buyer = app.CreateClient();
        var (_, attemptId) = await PrepareReadinessNotificationAsync(buyer, null);

        // Act
        using var response = await ReconcileAsync(buyer, attemptId);

        // Assert
        response.EnsureSuccessStatusCode();
        Assert.Empty(notifier.Messages);
    }

    [Fact]
    public async Task Issue_ShouldSkipNotification_WhenReturningExistingIssuance()
    {
        // Arrange
        var notifier = new RecordingOrderReadinessNotifier();
        using var app = new GiftCardApplication(services =>
            services.Replace(ServiceDescriptor.Singleton<IOrderReadinessNotifier>(notifier)));
        using var buyer = app.CreateClient();
        var (orderId, attemptId) = await PrepareReadinessNotificationAsync(buyer, "buyer@example.com");
        using var initial = await ReconcileAsync(buyer, attemptId);
        initial.EnsureSuccessStatusCode();
        Assert.Single(notifier.Messages);

        // Act
        using var replay = await buyer.PostAsync($"/api/orders/{orderId}/issuance", null);

        // Assert
        replay.EnsureSuccessStatusCode();
        Assert.Single(notifier.Messages);
    }

    [Fact]
    public async Task ReadOrder_ShouldExposeIssuedCards_WhenReadinessNotificationFails()
    {
        // Arrange
        var notifier = new RecordingOrderReadinessNotifier(fail: true);
        using var app = new GiftCardApplication(services =>
            services.Replace(ServiceDescriptor.Singleton<IOrderReadinessNotifier>(notifier)));
        using var buyer = app.CreateClient();
        var (orderId, attemptId) = await PrepareReadinessNotificationAsync(buyer, "buyer@example.com");
        using var reconciled = await ReconcileAsync(buyer, attemptId);
        reconciled.EnsureSuccessStatusCode();

        // Act
        var order = await ReadPurchaseAsync(buyer, orderId);

        // Assert
        Assert.Single(notifier.Messages);
        Assert.Equal("AwaitingReceiptConfirmation", order.GetProperty("orderStatus").GetString());
        var cards = order.GetProperty("issuance").GetProperty("cards");
        Assert.Equal(2, cards.GetArrayLength());
        Assert.All(cards.EnumerateArray(), card => Assert.NotEqual(Guid.Empty, card.GetProperty("code").GetGuid()));
    }

    private static async Task<(Guid OrderId, Guid AttemptId)> PrepareReadinessNotificationAsync(
        HttpClient buyer, string? email)
    {
        var (_, orderId, attemptId) = await StartPurchaseAsync(buyer);
        if (email is not null)
        {
            using var updated = await buyer.PutAsJsonAsync("/api/me/email", new { email });
            updated.EnsureSuccessStatusCode();
        }

        using var selected = await SelectAsync(buyer, attemptId, "Succeeded");
        selected.EnsureSuccessStatusCode();
        return (orderId, attemptId);
    }

    private sealed class RecordingOrderReadinessNotifier(bool fail = false) : IOrderReadinessNotifier
    {
        public List<OrderReadinessMessage> Messages { get; } = [];

        public void Send(OrderReadinessMessage message)
        {
            Messages.Add(message);
            if (fail)
            {
                throw new InvalidOperationException("Simulated notification failure.");
            }
        }
    }
}
