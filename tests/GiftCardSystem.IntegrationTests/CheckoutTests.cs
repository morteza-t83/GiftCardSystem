using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GiftCardSystem.Identity.Contracts;
using GiftCardSystem.Payments.Contracts;
using GiftCardSystem.Purchasing.Contracts;
using GiftCardSystem.Purchasing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GiftCardSystem.IntegrationTests;

[Collection("PostgreSQL")]
public sealed partial class CheckoutTests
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

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Checkout_ShouldCreateOnePurchase_WhenTwoRequestsTargetTheSameCart(bool hasFailedOrder, bool editCart)
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        var cartId = await SeedCartAsync(app, buyerId, editCart ? 3 : 2);
        if (hasFailedOrder)
        {
            await SeedPreviousOrderAsync(app, buyerId, cartId, PaymentStatus.Failed);
        }

        // Act
        var responses = await Task.WhenAll(CheckoutAsync(buyer, cartId), CheckoutAsync(buyer, cartId));

        // Assert
        using var created = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        using var rejected = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        await HttpAssertions.ErrorAsync(rejected, HttpStatusCode.Conflict, "CartPaymentInProgress");
        var orders = await buyer.GetFromJsonAsync<JsonElement[]>("/api/orders");
        Assert.Equal(editCart ? 2 : 1, orders!.Length);
        var attempts = orders.SelectMany(order => order.GetProperty("paymentAttempts").EnumerateArray()).ToArray();
        Assert.Equal(hasFailedOrder ? 2 : 1, attempts.Length);
        Assert.Single(attempts, attempt => attempt.GetProperty("paymentStatus").GetString() == "Pending");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Checkout_ShouldSnapshotTheCommittedCart_WhenAnEditRacesWithCheckout(bool hasFailedOrder)
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        var cartId = await SeedCartAsync(app, buyerId);

        Guid? previousOrderId = hasFailedOrder
            ? (await SeedPreviousOrderAsync(app, buyerId, cartId, PaymentStatus.Failed)).OrderId
            : null;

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
        if (previousOrderId is { } previousId)
        {
            var previous = await buyer.GetFromJsonAsync<JsonElement>($"/api/orders/{previousId}");
            Assert.Equal(quantity == 3 ? "Cancelled" : "AwaitingPayment", previous.GetProperty("orderStatus").GetString());
            Assert.Equal(quantity == 2, orderId == previousId);
        }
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

    [Fact]
    public async Task Checkout_ShouldReuseFixedOrderAndTrackBothAttempts_WhenAnUnchangedPurchaseFailed()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        var cartId = await SeedCartAsync(app, buyerId);
        var original = await SeedPreviousOrderAsync(app, buyerId, cartId, PaymentStatus.Failed, fee: 700);

        // Act
        using var response = await CheckoutAsync(buyer, cartId);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var retry = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(original.OrderId, retry.GetProperty("orderId").GetGuid());
        Assert.Equal(20_700, retry.GetProperty("payableAmount").GetInt64());
        var retryId = retry.GetProperty("paymentAttemptId").GetGuid();
        Assert.NotEqual(original.AttemptId, retryId);
        var orders = await buyer.GetFromJsonAsync<JsonElement[]>("/api/orders");
        var attempts = Assert.Single(orders!).GetProperty("paymentAttempts").EnumerateArray().ToArray();
        Assert.Equal(2, attempts.Length);
        Assert.Contains(attempts, attempt => attempt.GetProperty("paymentAttemptId").GetGuid() == original.AttemptId
            && attempt.GetProperty("paymentStatus").GetString() == "Failed");
        Assert.Contains(attempts, attempt => attempt.GetProperty("paymentAttemptId").GetGuid() == retryId
            && attempt.GetProperty("paymentStatus").GetString() == "Pending");
        var tracked = await buyer.GetFromJsonAsync<JsonElement>($"/api/payment-attempts/{retryId}");
        Assert.Equal(20_700, tracked.GetProperty("amount").GetInt64());
        await using var scope = app.Services.CreateAsyncScope();
        var connection = scope.ServiceProvider.GetRequiredService<DbConnection>();
        await connection.OpenAsync();
        await using var simulator = connection.CreateCommand();
        simulator.CommandText = """
            SELECT "Amount" FROM payments."SimulatedPayments" WHERE "PaymentAttemptId" = @attempt
            """;
        var parameter = simulator.CreateParameter();
        parameter.ParameterName = "attempt";
        parameter.Value = retryId;
        simulator.Parameters.Add(parameter);
        Assert.Equal(20_700L, await simulator.ExecuteScalarAsync());
    }

    [Fact]
    public async Task Checkout_ShouldCancelFailedOrderAndPreserveItsTerms_WhenCartContentsChange()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        var cartId = await SeedCartAsync(app, buyerId, quantity: 3);
        var original = await SeedPreviousOrderAsync(app, buyerId, cartId, PaymentStatus.Failed);

        // Act
        using var response = await CheckoutAsync(buyer, cartId);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var replacement = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEqual(original.OrderId, replacement.GetProperty("orderId").GetGuid());
        Assert.Equal(31_500, replacement.GetProperty("payableAmount").GetInt64());
        var oldOrder = await buyer.GetFromJsonAsync<JsonElement>($"/api/orders/{original.OrderId}");
        Assert.Equal("Cancelled", oldOrder.GetProperty("orderStatus").GetString());
        Assert.Equal(21_000, oldOrder.GetProperty("payableAmount").GetInt64());
        var attempt = Assert.Single(oldOrder.GetProperty("paymentAttempts").EnumerateArray());
        Assert.Equal(original.AttemptId, attempt.GetProperty("paymentAttemptId").GetGuid());
        Assert.Equal("Failed", attempt.GetProperty("paymentStatus").GetString());
    }

    [Fact]
    public async Task Checkout_ShouldCreateSeparateOrder_WhenBuyerChecksOutAnotherCartAfterPayment()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        var previousCartId = await SeedCartAsync(app, buyerId);
        var original = await SeedPreviousOrderAsync(app, buyerId, previousCartId, PaymentStatus.Succeeded);
        var cartId = await SeedCartAsync(app, buyerId);

        // Act
        using var response = await CheckoutAsync(buyer, cartId);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var purchase = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEqual(original.OrderId, purchase.GetProperty("orderId").GetGuid());
        var oldOrder = await buyer.GetFromJsonAsync<JsonElement>($"/api/orders/{original.OrderId}");
        Assert.Equal("Paid", oldOrder.GetProperty("orderStatus").GetString());
    }

    [Fact]
    public async Task Checkout_ShouldKeepOriginalOrderEligible_WhenReplacementRollsBackAfterAttemptSave()
    {
        // Arrange
        var failAfterSave = false;
        FailAfterSavingPaymentAttempt? failing = null;
        using var app = new GiftCardApplication(services =>
        {
            var original = services.Single(service => service.ServiceType == typeof(IPaymentAttempts));
            services.Replace(ServiceDescriptor.Scoped<IPaymentAttempts>(provider =>
            {
                var inner = (IPaymentAttempts)ActivatorUtilities.CreateInstance(provider, original.ImplementationType!);
                return failAfterSave ? failing = new(inner) : inner;
            }));
        });
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        var cartId = await SeedCartAsync(app, buyerId, quantity: 3);
        var purchase = await SeedPreviousOrderAsync(app, buyerId, cartId, PaymentStatus.Failed);
        failAfterSave = true;

        // Act
        using var response = await CheckoutAsync(buyer, cartId);

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var rolledBackAttempt = Assert.IsType<PaymentAttemptInfo>(failing?.SavedAttempt);
        var orders = await buyer.GetFromJsonAsync<JsonElement[]>("/api/orders");
        var originalOrder = Assert.Single(orders!);
        Assert.Equal(purchase.OrderId, originalOrder.GetProperty("orderId").GetGuid());
        Assert.Equal("AwaitingPayment", originalOrder.GetProperty("orderStatus").GetString());
        Assert.Equal(21_000, originalOrder.GetProperty("payableAmount").GetInt64());
        Assert.Equal(2, Assert.Single(originalOrder.GetProperty("items").EnumerateArray()).GetProperty("quantity").GetInt32());
        Assert.Equal(purchase.AttemptId, Assert.Single(originalOrder.GetProperty("paymentAttempts").EnumerateArray())
            .GetProperty("paymentAttemptId").GetGuid());
        using var missing = await buyer.GetAsync($"/api/payment-attempts/{rolledBackAttempt.PaymentAttemptId}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        var cart = await buyer.GetFromJsonAsync<JsonElement>($"/api/carts/{cartId}");
        Assert.True(cart.GetProperty("canEdit").GetBoolean());
        Assert.Equal(3, Assert.Single(cart.GetProperty("items").EnumerateArray()).GetProperty("quantity").GetInt32());
    }

    [Fact]
    public async Task Checkout_ShouldReuseOriginalOrder_WhenAnEarlierReplacementRolledBack()
    {
        // Arrange
        var failAfterSave = true;
        using var app = new GiftCardApplication(services =>
        {
            var original = services.Single(service => service.ServiceType == typeof(IPaymentAttempts));
            services.Replace(ServiceDescriptor.Scoped<IPaymentAttempts>(provider =>
            {
                var inner = (IPaymentAttempts)ActivatorUtilities.CreateInstance(provider, original.ImplementationType!);
                return failAfterSave ? new FailAfterSavingPaymentAttempt(inner) : inner;
            }));
        });
        using var buyer = app.CreateClient();
        var buyerId = await AuthorizeBuyerAsync(buyer);
        var cartId = await SeedCartAsync(app, buyerId, quantity: 3);
        var purchase = await SeedPreviousOrderAsync(app, buyerId, cartId, PaymentStatus.Failed, fee: 700);
        using var rejected = await CheckoutAsync(buyer, cartId);
        Assert.Equal(HttpStatusCode.InternalServerError, rejected.StatusCode);
        failAfterSave = false;
        var cart = await buyer.GetFromJsonAsync<JsonElement>($"/api/carts/{cartId}");
        var item = Assert.Single(cart.GetProperty("items").EnumerateArray()).GetProperty("itemId").GetGuid();
        using var restored = await buyer.PutAsJsonAsync($"/api/carts/{cartId}/items/{item}", new { quantity = 2 });
        restored.EnsureSuccessStatusCode();

        // Act
        using var response = await CheckoutAsync(buyer, cartId);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var retry = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(purchase.OrderId, retry.GetProperty("orderId").GetGuid());
        Assert.Equal(20_700, retry.GetProperty("payableAmount").GetInt64());
    }

    private static async Task<(Guid OrderId, Guid AttemptId)> SeedPreviousOrderAsync(
        GiftCardApplication app, Guid buyerId, Guid cartId, PaymentStatus outcome, int fee = 1_000)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PurchasingDbContext>();
        var orderId = Guid.NewGuid();
        var attemptId = Guid.NewGuid();
        var payable = 20_000L + fee;
        database.Orders.Add(new OrderRow
        {
            OrderId = orderId,
            CartId = cartId,
            UserId = buyerId,
            Status = outcome == PaymentStatus.Succeeded ? OrderStatus.Paid : OrderStatus.AwaitingPayment,
            CardTotal = 20_000,
            Fee = fee,
            PayableAmount = payable,
            Items = [new OrderItemRow { Amount = 10_000, Quantity = 2 }]
        });
        await using var transaction = await database.Database.BeginTransactionAsync();
        await database.SaveChangesAsync();
        await database.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO payments."OrderPayments" ("OrderId") VALUES ({orderId});
            INSERT INTO payments."PaymentAttempts" ("PaymentAttemptId", "OrderId", "Amount", "Status")
            VALUES ({attemptId}, {orderId}, {payable}, {(int)outcome});
            INSERT INTO payments."SimulatedPayments" ("PaymentAttemptId", "Amount", "Status")
            VALUES ({attemptId}, {payable}, {(int)outcome});
            """);
        await transaction.CommitAsync();
        return (orderId, attemptId);
    }

    private static void InterruptStart(IServiceCollection services, bool afterCommit)
    {
        var original = services.Single(service => service.ServiceType == typeof(IPaymentSimulator));
        services.Replace(ServiceDescriptor.Singleton<IPaymentSimulator>(provider =>
            new InterruptPaymentStart((IPaymentSimulator)original.ImplementationFactory!(provider), afterCommit)));
    }

    private static Task<HttpResponseMessage> CheckoutAsync(HttpClient client, Guid cartId) =>
        client.PostAsJsonAsync($"/api/carts/{cartId}/checkout", new { points = 0 });

    private static async Task<Guid> SeedCartAsync(GiftCardApplication app, Guid userId, int quantity = 2)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PurchasingDbContext>();
        var cart = new CartRow { CartId = Guid.NewGuid(), UserId = userId };
        cart.Items.Add(new CartItemRow
        {
            CartId = cart.CartId, ItemId = Guid.NewGuid(), Amount = 10_000, Quantity = quantity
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
