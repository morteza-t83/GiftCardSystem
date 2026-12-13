using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GiftCardSystem.Payments.Contracts;
using GiftCardSystem.Purchasing.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace GiftCardSystem.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class PaymentOutcomeTests
{
    [Theory]
    [InlineData("Succeeded")]
    [InlineData("Failed")]
    public async Task SelectOutcome_ShouldLeaveLocalPaymentPending_WhenBuyerChoosesAnOutcome(string outcome)
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var (cartId, orderId, attemptId) = await StartPurchaseAsync(buyer);

        // Act
        using var response = await SelectAsync(buyer, attemptId, outcome);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var selected = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(outcome, selected.GetProperty("paymentStatus").GetString());
        await AssertLocalStateAsync(buyer, cartId, orderId, attemptId, "Pending", "AwaitingPayment", 1);
    }

    [Theory]
    [InlineData("Succeeded", "Paid", 0)]
    [InlineData("Failed", "AwaitingPayment", 1)]
    public async Task Reconcile_ShouldCommitLocalEffects_WhenOutcomeIsDefinitive(
        string outcome, string orderStatus, int cartItemCount)
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var (cartId, orderId, attemptId) = await StartPurchaseAsync(buyer);
        using var selected = await SelectAsync(buyer, attemptId, outcome);
        selected.EnsureSuccessStatusCode();

        // Act
        using var response = await ReconcileAsync(buyer, attemptId);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(outcome, result.GetProperty("paymentStatus").GetString());
        Assert.Equal(orderStatus, result.GetProperty("orderStatus").GetString());
        await AssertLocalStateAsync(buyer, cartId, orderId, attemptId, outcome, orderStatus, cartItemCount);
    }

    [Theory]
    [InlineData("Succeeded")]
    [InlineData("Failed")]
    public async Task Reconcile_ShouldRollBackBothModules_WhenLocalCommitFails(string outcome)
    {
        // Arrange
        using var app = CreateAppWithCommitFailure();
        using var buyer = app.CreateClient();
        var (cartId, orderId, attemptId) = await StartPurchaseAsync(buyer);
        using var selected = await SelectAsync(buyer, attemptId, outcome);
        selected.EnsureSuccessStatusCode();

        // Act
        using var response = await ReconcileAsync(buyer, attemptId);

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.InternalServerError, "UnexpectedError");
        await AssertLocalStateAsync(buyer, cartId, orderId, attemptId, "Pending", "AwaitingPayment", 1);
        await AssertStoredSimulatorOutcomeAsync(app, attemptId, outcome);
    }

    [Theory]
    [InlineData("Succeeded", "Paid", 0)]
    [InlineData("Failed", "AwaitingPayment", 1)]
    public async Task Reconcile_ShouldRecordDurableOutcome_WhenFailedCommitIsRetried(
        string outcome, string orderStatus, int cartItemCount)
    {
        // Arrange
        using var app = CreateAppWithCommitFailure();
        using var buyer = app.CreateClient();
        var (cartId, orderId, attemptId) = await StartPurchaseAsync(buyer);
        using var selected = await SelectAsync(buyer, attemptId, outcome);
        selected.EnsureSuccessStatusCode();
        using var failed = await ReconcileAsync(buyer, attemptId);
        await HttpAssertions.ErrorAsync(failed, HttpStatusCode.InternalServerError, "UnexpectedError");

        // Act
        using var retry = await ReconcileAsync(buyer, attemptId);

        // Assert
        retry.EnsureSuccessStatusCode();
        await AssertLocalStateAsync(buyer, cartId, orderId, attemptId, outcome, orderStatus, cartItemCount);
    }

    [Fact]
    public async Task Reconcile_ShouldKeepCartLocked_WhenSimulatorOutcomeIsPending()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var (cartId, orderId, attemptId) = await StartPurchaseAsync(buyer);

        // Act
        using var response = await ReconcileAsync(buyer, attemptId);

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Pending", result.GetProperty("paymentStatus").GetString());
        await AssertLocalStateAsync(buyer, cartId, orderId, attemptId, "Pending", "AwaitingPayment", 1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Reconcile_ShouldLeavePurchasePending_WhenSimulatorPaymentDoesNotMatch(bool changeIdentifier)
    {
        // Arrange
        using var app = CreateAppWithSimulatorResponse((payment, _) => Task.FromResult(changeIdentifier
            ? payment with { PaymentAttemptId = Guid.NewGuid() }
            : payment with { Amount = payment.Amount + 1 }));
        using var buyer = app.CreateClient();
        var (cartId, orderId, attemptId) = await StartPurchaseAsync(buyer);
        using var selected = await SelectAsync(buyer, attemptId, "Succeeded");
        selected.EnsureSuccessStatusCode();

        // Act
        using var response = await ReconcileAsync(buyer, attemptId);

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.InternalServerError, "UnexpectedError");
        await AssertLocalStateAsync(buyer, cartId, orderId, attemptId, "Pending", "AwaitingPayment", 1);
    }

    [Theory]
    [InlineData("Succeeded", "Paid", 0)]
    [InlineData("Failed", "AwaitingPayment", 1)]
    public async Task Reconcile_ShouldApplyEffectsOnce_WhenRequestsRace(
        string outcome, string orderStatus, int cartItemCount)
    {
        // Arrange
        var outcomeReads = 0;
        var bothReadOutcome = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var app = CreateAppWithSimulatorResponse(async (payment, cancellationToken) =>
        {
            if (Interlocked.Increment(ref outcomeReads) == 2)
            {
                bothReadOutcome.SetResult();
            }

            await bothReadOutcome.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            return payment;
        });
        using var buyer = app.CreateClient();
        var (cartId, orderId, attemptId) = await StartPurchaseAsync(buyer);
        using var selected = await SelectAsync(buyer, attemptId, outcome);
        selected.EnsureSuccessStatusCode();

        // Act
        var responses = await Task.WhenAll(ReconcileAsync(buyer, attemptId), ReconcileAsync(buyer, attemptId));

        // Assert
        foreach (var response in responses)
        {
            using (response)
            {
                response.EnsureSuccessStatusCode();
                var result = await response.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Equal(outcome, result.GetProperty("paymentStatus").GetString());
                Assert.Equal(orderStatus, result.GetProperty("orderStatus").GetString());
            }
        }

        await AssertLocalStateAsync(buyer, cartId, orderId, attemptId, outcome, orderStatus, cartItemCount);
    }

    [Fact]
    public async Task Reconcile_ShouldPreserveRefilledCart_WhenEarlierRequestAppliesAfterRefill()
    {
        // Arrange
        var outcomeReads = 0;
        var firstReadOutcome = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resumeFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var app = CreateAppWithSimulatorResponse(async (payment, cancellationToken) =>
        {
            if (Interlocked.Increment(ref outcomeReads) == 1)
            {
                firstReadOutcome.SetResult();
                await resumeFirst.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            }

            return payment;
        });
        using var buyer = app.CreateClient();
        var (cartId, orderId, attemptId) = await StartPurchaseAsync(buyer);
        using var selected = await SelectAsync(buyer, attemptId, "Succeeded");
        selected.EnsureSuccessStatusCode();
        var earlierRequest = ReconcileAsync(buyer, attemptId);
        await firstReadOutcome.Task.WaitAsync(TimeSpan.FromSeconds(15));
        using var paid = await ReconcileAsync(buyer, attemptId);
        paid.EnsureSuccessStatusCode();
        using var refill = await AddItemAsync(buyer, cartId);
        refill.EnsureSuccessStatusCode();

        // Act
        resumeFirst.SetResult();
        using var response = await earlierRequest;

        // Assert
        response.EnsureSuccessStatusCode();
        await AssertLocalStateAsync(buyer, cartId, orderId, attemptId, "Succeeded", "Paid", 1);
        var cart = await buyer.GetFromJsonAsync<JsonElement>($"/api/carts/{cartId}");
        Assert.Equal(2, Assert.Single(cart.GetProperty("items").EnumerateArray()).GetProperty("quantity").GetInt32());
    }

    [Theory]
    [InlineData("Succeeded", "Succeeded", HttpStatusCode.OK, null)]
    [InlineData("Failed", "Failed", HttpStatusCode.OK, null)]
    [InlineData("Succeeded", "Failed", HttpStatusCode.Conflict, "PaymentOutcomeConflict")]
    [InlineData("Failed", "Succeeded", HttpStatusCode.Conflict, "PaymentOutcomeConflict")]
    public async Task SelectOutcome_ShouldPreserveTerminalOutcome_WhenSelectionIsRepeated(
        string first, string repeated, HttpStatusCode expectedStatus, string? errorCode)
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var (_, _, attemptId) = await StartPurchaseAsync(buyer);
        using var selected = await SelectAsync(buyer, attemptId, first);
        selected.EnsureSuccessStatusCode();

        // Act
        using var response = await SelectAsync(buyer, attemptId, repeated);

        // Assert
        Assert.Equal(expectedStatus, response.StatusCode);
        if (errorCode is not null)
        {
            await HttpAssertions.ErrorAsync(response, expectedStatus, errorCode);
        }

        await AssertStoredSimulatorOutcomeAsync(app, attemptId, first);
    }

    [Theory]
    [InlineData("Pending", "InvalidPaymentOutcome")]
    [InlineData("Unknown", "InvalidRequest")]
    public async Task SelectOutcome_ShouldRejectInvalidInput_WhenOutcomeIsNotTerminal(string outcome, string code)
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var (_, _, attemptId) = await StartPurchaseAsync(buyer);

        // Act
        using var response = await SelectAsync(buyer, attemptId, outcome);

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.BadRequest, code);
    }

    [Theory]
    [InlineData(true, true, HttpStatusCode.NotFound, "PaymentAttemptNotFound")]
    [InlineData(true, false, HttpStatusCode.NotFound, "PaymentAttemptNotFound")]
    [InlineData(false, true, HttpStatusCode.Unauthorized, "AuthenticationRequired")]
    [InlineData(false, false, HttpStatusCode.Unauthorized, "AuthenticationRequired")]
    public async Task ChangePayment_ShouldProtectAttempt_WhenCallerIsNotOwner(
        bool authenticated, bool select, HttpStatusCode status, string code)
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var owner = app.CreateClient();
        using var caller = app.CreateClient();
        var (_, _, attemptId) = await StartPurchaseAsync(owner);
        if (authenticated)
        {
            await AuthorizeAsync(caller);
        }

        // Act
        using var response = select ? await SelectAsync(caller, attemptId, "Succeeded") : await ReconcileAsync(caller, attemptId);

        // Assert
        await HttpAssertions.ErrorAsync(response, status, code);
    }

    private static Task<HttpResponseMessage> ReconcileAsync(HttpClient client, Guid attemptId) =>
        client.PostAsync($"/api/payment-attempts/{attemptId}/reconcile", null);

    private static async Task AssertStoredSimulatorOutcomeAsync(GiftCardApplication app, Guid attemptId, string outcome)
    {
        var dataSource = app.Services.GetRequiredService<NpgsqlDataSource>();
        await using var command = dataSource.CreateCommand("""
            SELECT "Status" FROM payments."SimulatedPayments" WHERE "PaymentAttemptId" = $1
            """);
        command.Parameters.Add(new() { Value = attemptId });
        var status = Assert.IsType<int>(await command.ExecuteScalarAsync());
        Assert.Equal(outcome, ((PaymentStatus)status).ToString());
    }

    private static GiftCardApplication CreateAppWithSimulatorResponse(
        Func<SimulatedPayment, CancellationToken, Task<SimulatedPayment>> modify) =>
        new(services =>
        {
            var original = services.Single(service => service.ServiceType == typeof(IPaymentSimulator));
            services.Replace(ServiceDescriptor.Singleton<IPaymentSimulator>(provider => new ModifySimulationResponse(
                (IPaymentSimulator)original.ImplementationFactory!(provider), modify)));
        });

    private static GiftCardApplication CreateAppWithCommitFailure()
    {
        var failNextCommit = 1;
        return new GiftCardApplication(services =>
        {
            var original = services.Single(service => service.ServiceType == typeof(IPaymentAttempts));
            services.Replace(ServiceDescriptor.Scoped<IPaymentAttempts>(provider => new FailPaymentOutcomeCommit(
                (IPaymentAttempts)ActivatorUtilities.CreateInstance(provider, original.ImplementationType!),
                provider.GetRequiredService<PurchasingDbContext>(),
                () => Interlocked.Exchange(ref failNextCommit, 0) == 1)));
        });
    }

    private static Task<HttpResponseMessage> SelectAsync(HttpClient client, Guid attemptId, string outcome) =>
        client.PostAsJsonAsync($"/api/simulation/payment-attempts/{attemptId}/result", new { outcome });

    private static async Task<(Guid CartId, Guid OrderId, Guid AttemptId)> StartPurchaseAsync(HttpClient buyer)
    {
        await AuthorizeAsync(buyer);
        using var cart = await buyer.PostAsync("/api/carts", null);
        cart.EnsureSuccessStatusCode();
        var cartId = (await cart.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("cartId").GetGuid();
        using var added = await AddItemAsync(buyer, cartId);
        added.EnsureSuccessStatusCode();
        using var checkout = await buyer.PostAsJsonAsync($"/api/carts/{cartId}/checkout", new { points = 0 });
        checkout.EnsureSuccessStatusCode();
        var purchase = await checkout.Content.ReadFromJsonAsync<JsonElement>();
        return (cartId, purchase.GetProperty("orderId").GetGuid(), purchase.GetProperty("paymentAttemptId").GetGuid());
    }

    private static async Task AuthorizeAsync(HttpClient buyer)
    {
        var credentials = new { username = $"buyer-{Guid.NewGuid():N}", password = "Example!Password123" };
        using var registration = await buyer.PostAsJsonAsync("/api/auth/register", credentials);
        registration.EnsureSuccessStatusCode();
        using var login = await buyer.PostAsJsonAsync("/api/auth/login", credentials);
        login.EnsureSuccessStatusCode();
        var authentication = await login.Content.ReadFromJsonAsync<JsonElement>();
        buyer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", authentication.GetProperty("accessToken").GetString());
    }

    private static Task<HttpResponseMessage> AddItemAsync(HttpClient client, Guid cartId) =>
        client.PostAsJsonAsync($"/api/carts/{cartId}/items", new { amount = 10_000, quantity = 2 });

    private static async Task AssertLocalStateAsync(HttpClient client, Guid cartId, Guid orderId, Guid attemptId,
        string paymentStatus, string orderStatus, int cartItemCount)
    {
        var attempt = await client.GetFromJsonAsync<JsonElement>($"/api/payment-attempts/{attemptId}");
        Assert.Equal(paymentStatus, attempt.GetProperty("paymentStatus").GetString());
        var order = await client.GetFromJsonAsync<JsonElement>($"/api/orders/{orderId}");
        Assert.Equal(orderStatus, order.GetProperty("orderStatus").GetString());
        Assert.Equal(2, Assert.Single(order.GetProperty("items").EnumerateArray()).GetProperty("quantity").GetInt32());
        var cart = await client.GetFromJsonAsync<JsonElement>($"/api/carts/{cartId}");
        Assert.Equal(paymentStatus != "Pending", cart.GetProperty("canEdit").GetBoolean());
        var items = cart.GetProperty("items");
        Assert.Equal(cartItemCount, items.GetArrayLength());
        if (cartItemCount == 1)
        {
            Assert.Equal(2, items[0].GetProperty("quantity").GetInt32());
        }
    }
}
