using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GiftCardSystem.Purchasing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GiftCardSystem.IntegrationTests;

public sealed partial class PaymentOutcomeTests
{
    [Fact]
    public async Task ConfirmReceipt_ShouldCompleteOrderAndAwardWholePoints_WhenBuyerConfirmsAfterIssuance()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var orderId = await IssuePurchaseAsync(buyer);
        // Act
        using var response = await ConfirmAsync(buyer, orderId);

        // Assert
        response.EnsureSuccessStatusCode();
        var receipt = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(orderId, receipt.GetProperty("orderId").GetGuid());
        Assert.Equal("Completed", receipt.GetProperty("orderStatus").GetString());
        Assert.Equal(4, receipt.GetProperty("awardedPoints").GetInt32());
        Assert.Equal(4, await ReadBalanceAsync(buyer));
        var completed = await ReadPurchaseAsync(buyer, orderId);
        Assert.Equal("Completed", completed.GetProperty("orderStatus").GetString());
    }

    [Fact]
    public async Task ConfirmReceipt_ShouldUseActualPaidAmount_WhenIssuedOrderHasADiscount()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var orderId = await IssuePurchaseAsync(buyer);
        // Current Checkout accepts zero points. Seed the persisted terms of a discounted issued order.
        using (var scope = app.Services.CreateScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<PurchasingDbContext>();
            await database.Orders.Where(order => order.OrderId == orderId).ExecuteUpdateAsync(update => update
                .SetProperty(order => order.Points, 20)
                .SetProperty(order => order.Discount, 2_000L)
                .SetProperty(order => order.PayableAmount, 19_000L));
        }

        // Act
        using var response = await ConfirmAsync(buyer, orderId);

        // Assert
        response.EnsureSuccessStatusCode();
        var receipt = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, receipt.GetProperty("awardedPoints").GetInt32());
        Assert.Equal(3, await ReadBalanceAsync(buyer));
    }

    [Fact]
    public async Task ReadOrder_ShouldLeaveReceiptUnconfirmed_WhenBuyerViewsIssuedCards()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var orderId = await IssuePurchaseAsync(buyer);

        // Act
        var order = await ReadPurchaseAsync(buyer, orderId);

        // Assert
        Assert.Equal("AwaitingReceiptConfirmation", order.GetProperty("orderStatus").GetString());
        var issuance = order.GetProperty("issuance");
        Assert.Equal(2, issuance.GetProperty("cards").GetArrayLength());
        Assert.False(issuance.TryGetProperty("receiptConfirmation", out _));
        Assert.Equal(0, await ReadBalanceAsync(buyer));
    }

    [Fact]
    public async Task ConfirmReceipt_ShouldConflict_WhenCardsHaveNotBeenIssued()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var (_, orderId, _) = await StartPurchaseAsync(buyer);

        // Act
        using var response = await ConfirmAsync(buyer, orderId);

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.Conflict, "OrderNotIssued");
        Assert.Equal(0, await ReadBalanceAsync(buyer));
    }

    [Fact]
    public async Task ConfirmReceipt_ShouldHideOrder_WhenCallerIsAnotherBuyer()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        using var otherBuyer = app.CreateClient();
        var orderId = await IssuePurchaseAsync(buyer);
        await AuthorizeAsync(otherBuyer);

        // Act
        using var response = await ConfirmAsync(otherBuyer, orderId);

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.NotFound, "OrderNotFound");
        Assert.Equal(0, await ReadBalanceAsync(buyer));
    }

    [Fact]
    public async Task ConfirmReceipt_ShouldReturnRecordedResult_WhenRetriedAfterClockAdvances()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var orderId = await IssuePurchaseAsync(buyer);
        using var first = await ConfirmAsync(buyer, orderId);
        first.EnsureSuccessStatusCode();
        app.Clock.UtcNow = app.Clock.UtcNow.AddMinutes(1);

        // Act
        using var replay = await ConfirmAsync(buyer, orderId);

        // Assert
        replay.EnsureSuccessStatusCode();
        Assert.Equal(await first.Content.ReadAsStringAsync(), await replay.Content.ReadAsStringAsync());
        Assert.Equal(4, await ReadBalanceAsync(buyer));
    }

    [Fact]
    public async Task ConfirmReceipt_ShouldAwardOnce_WhenTwoRequestsRunConcurrently()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var orderId = await IssuePurchaseAsync(buyer);

        // Act
        var responses = await Task.WhenAll(ConfirmAsync(buyer, orderId), ConfirmAsync(buyer, orderId));

        // Assert
        using var first = responses[0];
        using var second = responses[1];
        first.EnsureSuccessStatusCode();
        second.EnsureSuccessStatusCode();
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
        Assert.Equal(4, await ReadBalanceAsync(buyer));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task ConfirmReceipt_ShouldCompleteWithoutExtendingValidity_WhenCardsHaveExpired(int daysAfterExpiration)
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var username = $"buyer-{Guid.NewGuid():N}";
        var orderId = await IssuePurchaseAsync(buyer, username);
        var expiration = app.Clock.UtcNow.AddYears(1);
        app.Clock.UtcNow = expiration.AddDays(daysAfterExpiration);
        await LoginAsync(buyer, username);

        // Act
        using var response = await ConfirmAsync(buyer, orderId);

        // Assert
        response.EnsureSuccessStatusCode();
        var order = await ReadPurchaseAsync(buyer, orderId);
        Assert.Equal("Completed", order.GetProperty("orderStatus").GetString());
        Assert.All(order.GetProperty("issuance").GetProperty("cards").EnumerateArray(), card =>
        {
            Assert.Equal("Expired", card.GetProperty("status").GetString());
            Assert.Equal(expiration, card.GetProperty("expiresAt").GetDateTimeOffset());
        });
        Assert.Equal(4, await ReadBalanceAsync(buyer));
    }

    [Fact]
    public async Task ReadOrder_ShouldStayCompleted_WhenConfirmedCardsExpire()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var username = $"buyer-{Guid.NewGuid():N}";
        var orderId = await IssuePurchaseAsync(buyer, username);
        using var confirmed = await ConfirmAsync(buyer, orderId);
        confirmed.EnsureSuccessStatusCode();
        app.Clock.UtcNow = app.Clock.UtcNow.AddYears(1);
        await LoginAsync(buyer, username);

        // Act
        var order = await ReadPurchaseAsync(buyer, orderId);

        // Assert
        Assert.Equal("Completed", order.GetProperty("orderStatus").GetString());
        var issuance = order.GetProperty("issuance");
        Assert.All(issuance.GetProperty("cards").EnumerateArray(),
            card => Assert.Equal("Expired", card.GetProperty("status").GetString()));
        Assert.Equal(4, issuance.GetProperty("receiptConfirmation").GetProperty("awardedPoints").GetInt32());
        Assert.Equal(4, await ReadBalanceAsync(buyer));
    }

    [Fact]
    public async Task ConfirmReceipt_ShouldRollBackConfirmationAndAward_WhenOrderCompletionFails()
    {
        // Arrange
        using var app = new GiftCardApplication(services =>
            services.AddDbContext<PurchasingDbContext>((_, options) => options.AddInterceptors(new FailReceiptCompletion())));
        using var buyer = app.CreateClient();
        var orderId = await IssuePurchaseAsync(buyer);

        // Act
        using var response = await ConfirmAsync(buyer, orderId);

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var order = await ReadPurchaseAsync(buyer, orderId);
        Assert.Equal("AwaitingReceiptConfirmation", order.GetProperty("orderStatus").GetString());
        Assert.False(order.GetProperty("issuance").TryGetProperty("receiptConfirmation", out _));
        Assert.Equal(0, await ReadBalanceAsync(buyer));
    }

    private static async Task<Guid> IssuePurchaseAsync(HttpClient buyer, string? username = null)
    {
        var (_, orderId, attemptId) = await StartPurchaseAsync(buyer, username);
        using var selected = await SelectAsync(buyer, attemptId, "Succeeded");
        selected.EnsureSuccessStatusCode();
        using var reconciled = await ReconcileAsync(buyer, attemptId);
        reconciled.EnsureSuccessStatusCode();
        return orderId;
    }

    private static Task<HttpResponseMessage> ConfirmAsync(HttpClient buyer, Guid orderId) =>
        buyer.PostAsync($"/api/orders/{orderId}/receipt-confirmation", null);

    private static Task<JsonElement> ReadPurchaseAsync(HttpClient buyer, Guid orderId) =>
        buyer.GetFromJsonAsync<JsonElement>($"/api/orders/{orderId}");

    private static async Task<int> ReadBalanceAsync(HttpClient buyer) =>
        (await buyer.GetFromJsonAsync<JsonElement>("/api/me/loyalty")).GetProperty("balance").GetInt32();
}
