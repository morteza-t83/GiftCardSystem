using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GiftCardSystem.Identity.Contracts;
using GiftCardSystem.Payments.Contracts;
using GiftCardSystem.Purchasing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GiftCardSystem.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class CheckoutTests
{
    [Fact]
    public async Task Checkout_ShouldPersistFixedPurchase_WhenCartIsValid()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        var cartId = await SeedCartAsync(app, buyerId);

        // Act
        using var response = await CheckoutAsync(buyer, cartId);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var checkout = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("AwaitingPayment", checkout.GetProperty("orderStatus").GetString());
        Assert.Equal("Pending", checkout.GetProperty("paymentStatus").GetString());
        Assert.Equal(21_000, checkout.GetProperty("payableAmount").GetInt64());
        var orderId = checkout.GetProperty("orderId").GetGuid();
        var order = await buyer.GetFromJsonAsync<JsonElement>($"/api/orders/{orderId}");
        var item = Assert.Single(order.GetProperty("items").EnumerateArray());
        Assert.Equal(10_000, item.GetProperty("amount").GetInt32());
        Assert.Equal(2, item.GetProperty("quantity").GetInt32());
        Assert.Equal(1_000, order.GetProperty("fee").GetInt64());
        Assert.Equal(0, order.GetProperty("points").GetInt32());
        Assert.Equal(0, order.GetProperty("discount").GetInt64());
        Assert.Equal(21_000, order.GetProperty("payableAmount").GetInt64());
    }

    [Fact]
    public async Task Checkout_ShouldStoreIntegerStatuses_WhenPaymentIsPending()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        var cartId = await SeedCartAsync(app, buyerId);

        // Act
        using var response = await CheckoutAsync(buyer, cartId);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var checkout = await response.Content.ReadFromJsonAsync<JsonElement>();
        await using var scope = app.Services.CreateAsyncScope();
        var connection = scope.ServiceProvider.GetRequiredService<DbConnection>();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT o."Status", a."Status", s."Status"
            FROM purchasing."Orders" o
            JOIN payments."PaymentAttempts" a ON a."OrderId" = o."OrderId"
            JOIN payments."SimulatedPayments" s ON s."PaymentAttemptId" = a."PaymentAttemptId"
            WHERE a."PaymentAttemptId" = @attemptId
            """;
        var parameter = command.CreateParameter();
        parameter.ParameterName = "attemptId";
        parameter.Value = checkout.GetProperty("paymentAttemptId").GetGuid();
        command.Parameters.Add(parameter);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        for (var column = 0; column < reader.FieldCount; column++)
        {
            Assert.Equal(typeof(int), reader.GetFieldType(column));
            Assert.Equal(0, reader.GetInt32(column));
        }
    }

    [Fact]
    public async Task Checkout_ShouldRollBackBothModules_WhenTheAttemptSaveIsFollowedByFailure()
    {
        // Arrange
        FailAfterSavingPaymentAttempt? failing = null;
        using var app = new GiftCardApplication(services =>
        {
            var original = services.Single(service => service.ServiceType == typeof(IPaymentAttempts));
            services.Replace(ServiceDescriptor.Scoped<IPaymentAttempts>(provider =>
                failing = new((IPaymentAttempts)ActivatorUtilities.CreateInstance(provider, original.ImplementationType!))));
        });
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        var cartId = await SeedCartAsync(app, buyerId);

        // Act
        using var response = await CheckoutAsync(buyer, cartId);

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var attempt = Assert.IsType<PaymentAttemptInfo>(failing?.SavedAttempt);
        await using var scope = app.Services.CreateAsyncScope();
        var attempts = scope.ServiceProvider.GetRequiredService<IPaymentAttempts>();
        Assert.Null(await attempts.FindAsync(attempt.PaymentAttemptId, default));
        Assert.Empty((await buyer.GetFromJsonAsync<JsonElement[]>("/api/orders"))!);
        var cart = await buyer.GetFromJsonAsync<JsonElement>($"/api/carts/{cartId}");
        Assert.True(cart.GetProperty("canEdit").GetBoolean());
        Assert.Equal(2, Assert.Single(cart.GetProperty("items").EnumerateArray()).GetProperty("quantity").GetInt32());
    }

    [Fact]
    public async Task Checkout_ShouldExposeRecoveryPath_WhenStartResponseIsUnavailable()
    {
        // Arrange
        using var app = new GiftCardApplication(services => InterruptStart(services, afterCommit: true));
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        var cartId = await SeedCartAsync(app, buyerId);

        // Act
        using var response = await CheckoutAsync(buyer, cartId);

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var checkout = await response.Content.ReadFromJsonAsync<JsonElement>();
        var attemptId = checkout.GetProperty("paymentAttemptId").GetGuid();
        var path = $"/api/payment-attempts/{attemptId}/reconcile";
        Assert.Equal(path, checkout.GetProperty("recoveryPath").GetString());
        Assert.Equal(path, response.Headers.Location?.OriginalString);
        Assert.Equal("Pending", checkout.GetProperty("paymentStatus").GetString());
        var orders = await buyer.GetFromJsonAsync<JsonElement[]>("/api/orders");
        var listedAttempt = Assert.Single(Assert.Single(orders!).GetProperty("paymentAttempts").EnumerateArray());
        Assert.Equal(attemptId, listedAttempt.GetProperty("paymentAttemptId").GetGuid());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reconcile_ShouldRecoverSamePendingAttempt_WhenSimulatorStartWasInterrupted(bool afterCommit)
    {
        // Arrange
        using var app = new GiftCardApplication(services => InterruptStart(services, afterCommit));
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        var cartId = await SeedCartAsync(app, buyerId);
        using var checkout = await CheckoutAsync(buyer, cartId);
        var body = await checkout.Content.ReadFromJsonAsync<JsonElement>();
        var attemptId = body.GetProperty("paymentAttemptId").GetGuid();
        var simulator = (InterruptPaymentStart)app.Services.GetRequiredService<IPaymentSimulator>();

        // Act
        using var response = await buyer.PostAsync($"/api/payment-attempts/{attemptId}/reconcile", null);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var tracked = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(attemptId, tracked.GetProperty("paymentAttemptId").GetGuid());
        Assert.Equal("Pending", tracked.GetProperty("paymentStatus").GetString());
        Assert.Equal(21_000, tracked.GetProperty("amount").GetInt64());
        Assert.Equal(2, simulator.Calls.Count);
        Assert.All(simulator.Calls, command => Assert.Equal(new StartPaymentCommand(attemptId, 21_000), command));
        var cart = await buyer.GetFromJsonAsync<JsonElement>($"/api/carts/{cartId}");
        Assert.False(cart.GetProperty("canEdit").GetBoolean());
    }

    [Fact]
    public async Task Checkout_ShouldCreateOnePurchase_WhenTwoRequestsTargetTheSameCart()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        var cartId = await SeedCartAsync(app, buyerId);

        // Act
        var responses = await Task.WhenAll(CheckoutAsync(buyer, cartId), CheckoutAsync(buyer, cartId));

        // Assert
        using var created = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        using var rejected = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        await HttpAssertions.ErrorAsync(rejected, HttpStatusCode.Conflict, "CartPaymentInProgress");
        var orders = await buyer.GetFromJsonAsync<JsonElement[]>("/api/orders");
        Assert.Single(Assert.Single(orders!).GetProperty("paymentAttempts").EnumerateArray());
    }

    [Fact]
    public async Task Checkout_ShouldSnapshotTheCommittedCart_WhenAnEditRacesWithCheckout()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        var cartId = await SeedCartAsync(app, buyerId);

        // Act
        var responses = await Task.WhenAll(CheckoutAsync(buyer, cartId),
            buyer.PostAsJsonAsync($"/api/carts/{cartId}/items", new { amount = 10_000, quantity = 1 }));

        // Assert
        using var checkout = responses[0];
        using var edit = responses[1];
        Assert.Equal(HttpStatusCode.Created, checkout.StatusCode);
        Assert.Contains(edit.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });
        var quantity = edit.StatusCode == HttpStatusCode.OK ? 3 : 2;
        var body = await checkout.Content.ReadFromJsonAsync<JsonElement>();
        var orderId = body.GetProperty("orderId").GetGuid();
        var order = await buyer.GetFromJsonAsync<JsonElement>($"/api/orders/{orderId}");
        var cart = await buyer.GetFromJsonAsync<JsonElement>($"/api/carts/{cartId}");
        Assert.False(cart.GetProperty("canEdit").GetBoolean());
        Assert.Equal(quantity, Assert.Single(cart.GetProperty("items").EnumerateArray()).GetProperty("quantity").GetInt32());
        Assert.Equal(quantity, Assert.Single(order.GetProperty("items").EnumerateArray()).GetProperty("quantity").GetInt32());
        Assert.Equal(quantity == 3 ? 31_500 : 21_000, order.GetProperty("payableAmount").GetInt64());
    }

    [Fact]
    public async Task AddItem_ShouldRejectEdit_WhenPaymentIsPendingForTheCart()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        var cartId = await SeedCartAsync(app, buyerId);
        using var checkout = await CheckoutAsync(buyer, cartId);
        checkout.EnsureSuccessStatusCode();

        // Act
        using var response = await buyer.PostAsJsonAsync($"/api/carts/{cartId}/items", new { amount = 10_000, quantity = 1 });

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.Conflict, "CartPaymentInProgress");
    }

    [Fact]
    public async Task Checkout_ShouldAllowAnotherCart_WhenFirstCartHasPendingPayment()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        var cartId = await SeedCartAsync(app, buyerId);
        var otherCartId = await SeedCartAsync(app, buyerId);
        using var checkout = await CheckoutAsync(buyer, cartId);
        checkout.EnsureSuccessStatusCode();

        // Act
        using var response = await CheckoutAsync(buyer, otherCartId);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task ReadOrder_ShouldKeepOriginalTerms_WhenTheSourceCartChanges()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        var cartId = await SeedCartAsync(app, buyerId);
        using var checkout = await CheckoutAsync(buyer, cartId);
        var body = await checkout.Content.ReadFromJsonAsync<JsonElement>();
        var orderId = body.GetProperty("orderId").GetGuid();
        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PurchasingDbContext>();
        // Simulate a later cart change independently of the HTTP edit restriction.
        await database.CartItems.Where(item => item.CartId == cartId)
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.Quantity, 3));

        // Act
        var order = await buyer.GetFromJsonAsync<JsonElement>($"/api/orders/{orderId}");

        // Assert
        Assert.Equal(2, Assert.Single(order.GetProperty("items").EnumerateArray()).GetProperty("quantity").GetInt32());
        Assert.Equal(21_000, order.GetProperty("payableAmount").GetInt64());
    }

    [Fact]
    public async Task ReadAttempt_ShouldReturnLocalState_WhenStartWasInterrupted()
    {
        // Arrange
        using var app = new GiftCardApplication(services => InterruptStart(services, afterCommit: false));
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        var cartId = await SeedCartAsync(app, buyerId);
        using var checkout = await CheckoutAsync(buyer, cartId);
        var body = await checkout.Content.ReadFromJsonAsync<JsonElement>();
        var attemptId = body.GetProperty("paymentAttemptId").GetGuid();
        var simulator = (InterruptPaymentStart)app.Services.GetRequiredService<IPaymentSimulator>();

        // Act
        var tracked = await buyer.GetFromJsonAsync<JsonElement>($"/api/payment-attempts/{attemptId}");

        // Assert
        Assert.Equal("Pending", tracked.GetProperty("paymentStatus").GetString());
        Assert.Equal(21_000, tracked.GetProperty("amount").GetInt64());
        Assert.Single(simulator.Calls);
    }

    [Theory]
    [InlineData("/api/orders/{orderId}", "GET", "OrderNotFound")]
    [InlineData("/api/payment-attempts/{attemptId}", "GET", "PaymentAttemptNotFound")]
    [InlineData("/api/payment-attempts/{attemptId}/reconcile", "POST", "PaymentAttemptNotFound")]
    public async Task TrackPurchase_ShouldReturnNotFound_WhenAnotherBuyerOwnsIt(string path, string method, string errorCode)
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        using var otherBuyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        await AuthorizeBuyerAsync(otherBuyer);
        var cartId = await SeedCartAsync(app, buyerId);
        using var checkout = await CheckoutAsync(buyer, cartId);
        var body = await checkout.Content.ReadFromJsonAsync<JsonElement>();
        using var request = new HttpRequestMessage(new HttpMethod(method), path
            .Replace("{orderId}", body.GetProperty("orderId").GetGuid().ToString())
            .Replace("{attemptId}", body.GetProperty("paymentAttemptId").GetGuid().ToString()));

        // Act
        using var response = await otherBuyer.SendAsync(request);

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.NotFound, errorCode);
    }

    [Fact]
    public async Task ListOrders_ShouldExcludeOrders_WhenAnotherBuyerOwnsThem()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        using var otherBuyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        await AuthorizeBuyerAsync(otherBuyer);
        var cartId = await SeedCartAsync(app, buyerId);
        using var checkout = await CheckoutAsync(buyer, cartId);
        checkout.EnsureSuccessStatusCode();

        // Act
        var orders = await otherBuyer.GetFromJsonAsync<JsonElement[]>("/api/orders");

        // Assert
        Assert.NotNull(orders);
        Assert.Empty(orders);
    }

    private static void InterruptStart(IServiceCollection services, bool afterCommit)
    {
        var original = services.Single(service => service.ServiceType == typeof(IPaymentSimulator));
        services.Replace(ServiceDescriptor.Singleton<IPaymentSimulator>(provider =>
            new InterruptPaymentStart((IPaymentSimulator)original.ImplementationFactory!(provider), afterCommit)));
    }

    private static Task<HttpResponseMessage> CheckoutAsync(HttpClient client, Guid cartId) =>
        client.PostAsJsonAsync($"/api/carts/{cartId}/checkout", new { points = 0 });

    private static async Task<Guid> SeedCartAsync(GiftCardApplication app, Guid userId)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PurchasingDbContext>();
        var cart = new CartRow { CartId = Guid.NewGuid(), UserId = userId };
        cart.Items.Add(new CartItemRow
        {
            CartId = cart.CartId, ItemId = Guid.NewGuid(), Amount = 10_000, Quantity = 2
        });
        database.Carts.Add(cart);
        await database.SaveChangesAsync();
        return cart.CartId;
    }

    private static async Task<Guid> AuthorizeBuyerAsync(HttpClient client)
    {
        var credentials = new { username = $"buyer-{Guid.NewGuid():N}", password = "Example!Password123" };
        using var registered = await client.PostAsJsonAsync("/api/auth/register", credentials);
        registered.EnsureSuccessStatusCode();
        var user = (await registered.Content.ReadFromJsonAsync<UserInfo>())!;
        using var login = await client.PostAsJsonAsync("/api/auth/login", credentials);
        login.EnsureSuccessStatusCode();
        var token = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", token.GetProperty("accessToken").GetString());
        return user.UserId;
    }
}
