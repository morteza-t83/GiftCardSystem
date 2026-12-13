using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GiftCardSystem.Loyalty.Contracts;
using GiftCardSystem.Loyalty.Infrastructure.Persistence;
using GiftCardSystem.Loyalty.Domain;
using Microsoft.EntityFrameworkCore;
using GiftCardSystem.Payments.Contracts;
using GiftCardSystem.Purchasing.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GiftCardSystem.IntegrationTests;

public sealed partial class CheckoutTests
{
    [Fact]
    public async Task Checkout_ShouldRejectPoints_WhenTheBuyerHasNoAvailableBalance()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        var cartId = await SeedCartAsync(app, buyerId);

        // Act
        using var response = await CheckoutWithPointsAsync(buyer, cartId, 1);

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.Conflict, "InsufficientPoints");
        Assert.Empty((await buyer.GetFromJsonAsync<JsonElement[]>("/api/orders"))!);
        Assert.Equal(new LoyaltyAccountInfo(0, 0, 0),
            await buyer.GetFromJsonAsync<LoyaltyAccountInfo>("/api/me/loyalty"));
    }

    [Fact]
    public async Task Checkout_ShouldRejectDiscount_WhenItExceedsTheCap()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        var cartId = await SeedCartAsync(app, buyerId, quantity: 1);

        // Act
        using var response = await CheckoutWithPointsAsync(buyer, cartId, 53);

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.BadRequest, "DiscountCapExceeded");
    }

    [Fact]
    public async Task Checkout_ShouldReservePointsOnlyOnce_WhenIndependentCartsCompete()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        await SeedPointBalanceAsync(app, buyerId);
        var firstCart = await SeedCartAsync(app, buyerId);
        var secondCart = await SeedCartAsync(app, buyerId);

        // Act
        var responses = await Task.WhenAll(CheckoutWithPointsAsync(buyer, firstCart, 20),
            CheckoutWithPointsAsync(buyer, secondCart, 20));

        // Assert
        using var accepted = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        using var rejected = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        await HttpAssertions.ErrorAsync(rejected, HttpStatusCode.Conflict, "InsufficientPoints");
        Assert.Equal(new LoyaltyAccountInfo(21, 20, 1), await ReadLoyaltyAsync(buyer));
    }

    [Fact]
    public async Task Reconcile_ShouldRetainReservation_WhenOutcomeIsPending()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        await SeedPointBalanceAsync(app, buyerId);
        var cart = await SeedCartAsync(app, buyerId);
        var (_, attemptId) = await StartPointsPurchaseAsync(buyer, cart, 20);

        // Act
        using var reconcile = await ReconcilePointsPurchaseAsync(buyer, attemptId);
        // Assert
        Assert.Equal("Pending", (await ReadJsonAsync(reconcile)).GetProperty("paymentStatus").GetString());
        Assert.Equal(new LoyaltyAccountInfo(21, 20, 1), await ReadLoyaltyAsync(buyer));
    }

    [Theory]
    [InlineData("Succeeded", 1)]
    [InlineData("Failed", 21)]
    public async Task Reconcile_ShouldSettlePointsOnce_WhenDefinitiveOutcomeIsReplayed(string outcome, int balance)
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        await SeedPointBalanceAsync(app, buyerId);
        var cart = await SeedCartAsync(app, buyerId);
        var (_, attemptId) = await StartPointsPurchaseAsync(buyer, cart, 20);
        await SelectPointsOutcomeAsync(buyer, attemptId, outcome);
        using var first = await ReconcilePointsPurchaseAsync(buyer, attemptId);
        first.EnsureSuccessStatusCode();

        // Act
        using var replay = await ReconcilePointsPurchaseAsync(buyer, attemptId);

        // Assert
        Assert.Equal(outcome, (await ReadJsonAsync(replay)).GetProperty("paymentStatus").GetString());
        Assert.Equal(new LoyaltyAccountInfo(balance, 0, balance), await ReadLoyaltyAsync(buyer));
    }

    [Fact]
    public async Task Checkout_ShouldReuseFixedOrder_WhenRetryTermsAreUnchanged()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        await SeedPointBalanceAsync(app, buyerId);
        var cart = await SeedCartAsync(app, buyerId);
        var (originalOrder, originalAttempt) = await FailPointsPurchaseAsync(buyer, cart);

        // Act
        using var retry = await CheckoutWithPointsAsync(buyer, cart, 20);

        // Assert
        var next = await ReadJsonAsync(retry);
        Assert.Equal(originalOrder, next.GetProperty("orderId").GetGuid());
        Assert.NotEqual(originalAttempt, next.GetProperty("paymentAttemptId").GetGuid());
        Assert.Equal(19_000, next.GetProperty("payableAmount").GetInt64());
        Assert.Equal(new LoyaltyAccountInfo(21, 20, 1), await ReadLoyaltyAsync(buyer));
    }

    [Fact]
    public async Task Checkout_ShouldReplaceFixedOrder_WhenRetryDiscountChanges()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        await SeedPointBalanceAsync(app, buyerId);
        var cart = await SeedCartAsync(app, buyerId);
        var (originalOrder, originalAttempt) = await FailPointsPurchaseAsync(buyer, cart);

        // Act
        using var retry = await CheckoutWithPointsAsync(buyer, cart, 10);

        // Assert
        var next = await ReadJsonAsync(retry);
        Assert.NotEqual(originalOrder, next.GetProperty("orderId").GetGuid());
        Assert.NotEqual(originalAttempt, next.GetProperty("paymentAttemptId").GetGuid());
        Assert.Equal(20_000, next.GetProperty("payableAmount").GetInt64());
        var original = await buyer.GetFromJsonAsync<JsonElement>($"/api/orders/{originalOrder}");
        Assert.Equal("Cancelled", original.GetProperty("orderStatus").GetString());
        Assert.Equal(19_000, original.GetProperty("payableAmount").GetInt64());
        Assert.Equal(new LoyaltyAccountInfo(21, 10, 11), await ReadLoyaltyAsync(buyer));
    }

    [Fact]
    public async Task Checkout_ShouldPreserveFixedOrder_WhenRetryCannotReservePoints()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        await SeedPointBalanceAsync(app, buyerId);
        var cart = await SeedCartAsync(app, buyerId);
        var (originalOrder, _) = await FailPointsPurchaseAsync(buyer, cart);
        var otherCart = await SeedCartAsync(app, buyerId);
        await StartPointsPurchaseAsync(buyer, otherCart, 20);

        // Act
        using var retry = await CheckoutWithPointsAsync(buyer, cart, 20);

        // Assert
        await HttpAssertions.ErrorAsync(retry, HttpStatusCode.Conflict, "InsufficientPoints");
        var original = await buyer.GetFromJsonAsync<JsonElement>($"/api/orders/{originalOrder}");
        Assert.Equal("AwaitingPayment", original.GetProperty("orderStatus").GetString());
        Assert.Equal(19_000, original.GetProperty("payableAmount").GetInt64());
        Assert.Single(original.GetProperty("paymentAttempts").EnumerateArray());
        Assert.Equal(new LoyaltyAccountInfo(21, 20, 1), await ReadLoyaltyAsync(buyer));
    }

    private static async Task<(Guid OrderId, Guid AttemptId)> FailPointsPurchaseAsync(HttpClient buyer, Guid cart)
    {
        var purchase = await StartPointsPurchaseAsync(buyer, cart, 20);
        await SelectPointsOutcomeAsync(buyer, purchase.AttemptId, "Failed");
        using var failed = await ReconcilePointsPurchaseAsync(buyer, purchase.AttemptId);
        failed.EnsureSuccessStatusCode();
        return purchase;
    }

    [Fact]
    public async Task ConfirmReceipt_ShouldAwardOnActualPaidAmount_WhenEarnedPointsFundTheDiscount()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        await EarnPointsAsync(app, buyer, buyerId);
        var cart = await SeedCartAsync(app, buyerId);
        var (orderId, attemptId) = await StartPointsPurchaseAsync(buyer, cart, 20);
        await SelectPointsOutcomeAsync(buyer, attemptId, "Succeeded");
        using var paid = await ReconcilePointsPurchaseAsync(buyer, attemptId);
        paid.EnsureSuccessStatusCode();

        // Act
        using var response = await buyer.PostAsync($"/api/orders/{orderId}/receipt-confirmation", null);

        // Assert
        Assert.Equal(3, (await ReadJsonAsync(response)).GetProperty("awardedPoints").GetInt32());
        Assert.Equal(19_000, (await ReadJsonAsync(paid)).GetProperty("amount").GetInt64());
        var order = await buyer.GetFromJsonAsync<JsonElement>($"/api/orders/{orderId}");
        Assert.Equal(19_000, order.GetProperty("payableAmount").GetInt64());
        Assert.Equal(2_000, order.GetProperty("discount").GetInt64());
        Assert.Equal(20, order.GetProperty("points").GetInt32());
        Assert.Equal(new LoyaltyAccountInfo(4, 0, 4), await ReadLoyaltyAsync(buyer));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Checkout_ShouldRollBackOrderAttemptAndReservation_WhenCommitFails(bool replacement)
    {
        // Arrange
        var fail = false;
        using var app = new GiftCardApplication(services => FailLoyaltyPurchaseCommit(services, () => false, () => fail));
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        await SeedPointBalanceAsync(app, buyerId);
        var cart = await SeedCartAsync(app, buyerId);
        Guid? previousOrder = null;
        if (replacement)
        {
            var (orderId, attemptId) = await StartPointsPurchaseAsync(buyer, cart, 20);
            previousOrder = orderId;
            await SelectPointsOutcomeAsync(buyer, attemptId, "Failed");
            using var failed = await ReconcilePointsPurchaseAsync(buyer, attemptId);
            failed.EnsureSuccessStatusCode();
        }

        fail = true;

        // Act
        using var response = await CheckoutWithPointsAsync(buyer, cart, 10);

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(new LoyaltyAccountInfo(21, 0, 21), await ReadLoyaltyAsync(buyer));
        var currentCart = await buyer.GetFromJsonAsync<JsonElement>($"/api/carts/{cart}");
        Assert.True(currentCart.GetProperty("canEdit").GetBoolean());
        var orders = (await buyer.GetFromJsonAsync<JsonElement[]>("/api/orders"))!;
        Assert.Equal(replacement ? 1 : 0, orders.Length);
        var reservations = await ReadReservationsAsync(app, buyerId);
        if (replacement)
        {
            Assert.Equal(PointReservationStatus.Released, Assert.Single(reservations).Status);
        }
        else
        {
            Assert.Empty(reservations);
        }

        if (previousOrder is { } id)
        {
            var previous = await buyer.GetFromJsonAsync<JsonElement>($"/api/orders/{id}");
            Assert.Equal("AwaitingPayment", previous.GetProperty("orderStatus").GetString());
            Assert.Single(previous.GetProperty("paymentAttempts").EnumerateArray());
        }
    }

    [Theory]
    [InlineData("Succeeded")]
    [InlineData("Failed")]
    public async Task Reconcile_ShouldRetainPendingAttemptAndReservation_WhenCommitFails(string outcome)
    {
        // Arrange
        var fail = false;
        using var app = new GiftCardApplication(services => FailLoyaltyPurchaseCommit(services, () => fail, () => false));
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        await SeedPointBalanceAsync(app, buyerId);
        var cart = await SeedCartAsync(app, buyerId);
        var (orderId, attemptId) = await StartPointsPurchaseAsync(buyer, cart, 20);
        await SelectPointsOutcomeAsync(buyer, attemptId, outcome);
        fail = true;

        // Act
        using var response = await ReconcilePointsPurchaseAsync(buyer, attemptId);

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(new LoyaltyAccountInfo(21, 20, 1), await ReadLoyaltyAsync(buyer));
        var order = await buyer.GetFromJsonAsync<JsonElement>($"/api/orders/{orderId}");
        Assert.Equal("AwaitingPayment", order.GetProperty("orderStatus").GetString());
        var attempt = Assert.Single(order.GetProperty("paymentAttempts").EnumerateArray());
        Assert.Equal("Pending", attempt.GetProperty("paymentStatus").GetString());
        var currentCart = await buyer.GetFromJsonAsync<JsonElement>($"/api/carts/{cart}");
        Assert.False(currentCart.GetProperty("canEdit").GetBoolean());
        var reservation = Assert.Single(await ReadReservationsAsync(app, buyerId));
        Assert.Equal(attemptId, reservation.PaymentAttemptId);
        Assert.Equal(PointReservationStatus.Reserved, reservation.Status);
        Assert.Single(currentCart.GetProperty("items").EnumerateArray());
    }

    private static async Task<PointReservationRow[]> ReadReservationsAsync(GiftCardApplication app, Guid buyerId)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<LoyaltyDbContext>();
        return await database.PointReservations.AsNoTracking().Where(row => row.UserId == buyerId).ToArrayAsync();
    }

    private static void FailLoyaltyPurchaseCommit(IServiceCollection services, Func<bool> failOutcome, Func<bool> failCheckout)
    {
        var original = services.Single(service => service.ServiceType == typeof(IPaymentAttempts));
        services.Replace(ServiceDescriptor.Scoped<IPaymentAttempts>(provider =>
            new FailPurchaseCommit(
                (IPaymentAttempts)ActivatorUtilities.CreateInstance(provider, original.ImplementationType!),
                provider.GetRequiredService<PurchasingDbContext>(), failOutcome, failCheckout)));
    }

    private static async Task SeedPointBalanceAsync(GiftCardApplication app, Guid buyerId)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<LoyaltyDatabase>();
        await using var connection = scope.ServiceProvider.GetRequiredService<DbConnection>();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var enlistment = await database.EnlistAsync(transaction, CancellationToken.None);
        var loyalty = scope.ServiceProvider.GetRequiredService<ILoyaltyAccounts>();
        await loyalty.AwardPurchasePointsAsync(buyerId, 105_000, CancellationToken.None);
        await transaction.CommitAsync();
    }

    private static async Task EarnPointsAsync(GiftCardApplication app, HttpClient buyer, Guid buyerId)
    {
        var cart = await SeedCartAsync(app, buyerId, quantity: 10);
        var (orderId, attemptId) = await StartPointsPurchaseAsync(buyer, cart, 0);
        await SelectPointsOutcomeAsync(buyer, attemptId, "Succeeded");
        using var reconciliation = await ReconcilePointsPurchaseAsync(buyer, attemptId);
        reconciliation.EnsureSuccessStatusCode();
        using var receipt = await buyer.PostAsync($"/api/orders/{orderId}/receipt-confirmation", null);
        receipt.EnsureSuccessStatusCode();
    }

    private static async Task<(Guid OrderId, Guid AttemptId)> StartPointsPurchaseAsync(
        HttpClient buyer, Guid cart, int points)
    {
        using var response = await CheckoutWithPointsAsync(buyer, cart, points);
        var body = await ReadJsonAsync(response);
        return (body.GetProperty("orderId").GetGuid(), body.GetProperty("paymentAttemptId").GetGuid());
    }

    private static async Task SelectPointsOutcomeAsync(HttpClient buyer, Guid attempt, string outcome)
    {
        using var response = await buyer.PostAsJsonAsync($"/api/simulation/payment-attempts/{attempt}/result", new { outcome });
        response.EnsureSuccessStatusCode();
    }

    private static Task<HttpResponseMessage> ReconcilePointsPurchaseAsync(HttpClient buyer, Guid attempt) =>
        buyer.PostAsync($"/api/payment-attempts/{attempt}/reconcile", null);

    private static Task<LoyaltyAccountInfo?> ReadLoyaltyAsync(HttpClient buyer) =>
        buyer.GetFromJsonAsync<LoyaltyAccountInfo>("/api/me/loyalty");

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static Task<HttpResponseMessage> CheckoutWithPointsAsync(HttpClient client, Guid cartId, int points) =>
        client.PostAsJsonAsync($"/api/carts/{cartId}/checkout", new { points });
}
