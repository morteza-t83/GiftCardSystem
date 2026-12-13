using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GiftCardSystem.GiftCards.Contracts;
using GiftCardSystem.Identity.Contracts;
using GiftCardSystem.Payments.Contracts;
using GiftCardSystem.Purchasing.Contracts;
using GiftCardSystem.Purchasing.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using GiftCardSystem.GiftCards.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GiftCardSystem.IntegrationTests;

[Collection("PostgreSQL")]
public sealed partial class PaymentOutcomeTests
{
    [Fact]
    public async Task Reconcile_ShouldReportRetry_WhenIssuanceFailsAfterSavingCards()
    {
        // Arrange
        var fail = new FailAfterSavingCards();
        using var app = new GiftCardApplication(services =>
            services.ConfigureDbContext<GiftCardsDbContext>(options => options.AddInterceptors(fail)));
        using var buyer = app.CreateClient();
        var (_, orderId, attemptId) = await StartPurchaseAsync(buyer);
        using var selected = await SelectAsync(buyer, attemptId, "Succeeded");
        selected.EnsureSuccessStatusCode();

        // Act
        using var response = await ReconcileAsync(buyer, attemptId);

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Succeeded", result.GetProperty("paymentStatus").GetString());
        Assert.Equal("Paid", result.GetProperty("orderStatus").GetString());
        Assert.True(result.GetProperty("canRetryIssuance").GetBoolean());
        Assert.False(result.GetProperty("cardsIssued").GetBoolean());
        var order = await buyer.GetFromJsonAsync<JsonElement>($"/api/orders/{orderId}");
        Assert.False(order.TryGetProperty("issuance", out _));
        var dataSource = app.Services.GetRequiredService<NpgsqlDataSource>();
        await using var command = dataSource.CreateCommand("""
            SELECT count(*) FROM gift_cards."Issuances" WHERE "OrderId" = $1
            """);
        command.Parameters.Add(new() { Value = orderId });
        Assert.Equal(0L, Assert.IsType<long>(await command.ExecuteScalarAsync()));
    }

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
    [InlineData("Succeeded", "AwaitingReceiptConfirmation", 0)]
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
    [InlineData("Succeeded", "AwaitingReceiptConfirmation", 0)]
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
    [InlineData("Succeeded", "AwaitingReceiptConfirmation", 0)]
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
    public async Task Reconcile_ShouldPreserveNewCart_WhenEarlierRequestResumesAfterSuccessfulPayment()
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
        using var newCart = await buyer.PostAsync("/api/carts", null);
        newCart.EnsureSuccessStatusCode();
        var newCartId = (await newCart.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("cartId").GetGuid();
        using var added = await AddItemAsync(buyer, newCartId);
        added.EnsureSuccessStatusCode();

        // Act
        resumeFirst.SetResult();
        using var response = await earlierRequest;

        // Assert
        response.EnsureSuccessStatusCode();
        await AssertLocalStateAsync(buyer, cartId, orderId, attemptId, "Succeeded", "AwaitingReceiptConfirmation", 0);
        var cart = await buyer.GetFromJsonAsync<JsonElement>($"/api/carts/{newCartId}");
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

    [Fact]
    public async Task Issue_ShouldReturnOneCollection_WhenConcurrentRetriesFollowFailedIssuance()
    {
        // Arrange
        var fail = new FailAfterSavingCards();
        using var app = new GiftCardApplication(services =>
            services.ConfigureDbContext<GiftCardsDbContext>(options => options.AddInterceptors(fail)));
        using var buyer = app.CreateClient();
        var (_, orderId, attemptId) = await StartPurchaseAsync(buyer);
        using var selected = await SelectAsync(buyer, attemptId, "Succeeded");
        selected.EnsureSuccessStatusCode();
        using var reconciled = await ReconcileAsync(buyer, attemptId);
        reconciled.EnsureSuccessStatusCode();
        var url = $"/api/orders/{orderId}/issuance";

        // Act
        var responses = await Task.WhenAll(buyer.PostAsync(url, null), buyer.PostAsync(url, null));

        // Assert
        using var first = responses[0];
        using var second = responses[1];
        first.EnsureSuccessStatusCode();
        second.EnsureSuccessStatusCode();
        var issued = await first.Content.ReadFromJsonAsync<JsonElement>();
        var replay = await second.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("AwaitingReceiptConfirmation", issued.GetProperty("orderStatus").GetString());
        Assert.True(JsonElement.DeepEquals(issued, replay));
        Assert.Equal(2L, await CountIssuedCardsAsync(app, orderId));

        var attempt = await buyer.GetFromJsonAsync<JsonElement>($"/api/payment-attempts/{attemptId}");
        Assert.Equal("Succeeded", attempt.GetProperty("paymentStatus").GetString());
    }

    [Fact]
    public async Task Issue_ShouldReturnExistingCollection_WhenCalledThroughTheModuleContract()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var (_, orderId, attemptId) = await StartPurchaseAsync(buyer);
        using var selected = await SelectAsync(buyer, attemptId, "Succeeded");
        selected.EnsureSuccessStatusCode();
        using var reconciled = await ReconcileAsync(buyer, attemptId);
        reconciled.EnsureSuccessStatusCode();
        var user = (await buyer.GetFromJsonAsync<UserInfo>("/api/me"))!;

        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var connection = services.GetRequiredService<DbConnection>();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var purchasing = await services.GetRequiredService<PurchasingDatabase>()
            .EnlistAsync(transaction, CancellationToken.None);
        await using var giftCards = await services.GetRequiredService<GiftCardsDatabase>()
            .EnlistAsync(transaction, CancellationToken.None);
        var order = (await services.GetRequiredService<IOrders>()
            .LockOwnedAsync(user.UserId, orderId, CancellationToken.None))!;
        var items = order.Items.Select(item => new PurchasedCardItem(item.Amount, item.Quantity)).ToArray();
        var issuances = services.GetRequiredService<IGiftCardIssuances>();
        var original = (await issuances.FindAsync(orderId, CancellationToken.None))!;

        // Act
        var replay = await issuances.IssueAsync(orderId, items, CancellationToken.None);

        // Assert
        Assert.False(replay.Created);
        Assert.Equal(orderId, replay.Issuance.OrderId);
        Assert.Equal(original.Cards.ToArray(), replay.Issuance.Cards.ToArray());
    }

    [Fact]
    public async Task ReadOrder_ShouldShowExpiredCards_WhenClockReachesTheGregorianAnniversary()
    {
        // Arrange
        using var app = new GiftCardApplication();
        app.Clock.UtcNow = new(2028, 2, 29, 12, 0, 0, TimeSpan.Zero);
        using var buyer = app.CreateClient();
        var username = $"buyer-{Guid.NewGuid():N}";
        var (_, orderId, attemptId) = await StartPurchaseAsync(buyer, username);
        using var selected = await SelectAsync(buyer, attemptId, "Succeeded");
        selected.EnsureSuccessStatusCode();
        using var reconciled = await ReconcileAsync(buyer, attemptId);
        reconciled.EnsureSuccessStatusCode();
        var expiresAt = new DateTimeOffset(2029, 2, 28, 12, 0, 0, TimeSpan.Zero);
        app.Clock.UtcNow = expiresAt;
        await LoginAsync(buyer, username);

        // Act
        var order = await buyer.GetFromJsonAsync<JsonElement>($"/api/orders/{orderId}");

        // Assert
        var cards = order.GetProperty("issuance").GetProperty("cards");
        Assert.Equal(2, cards.GetArrayLength());
        Assert.All(cards.EnumerateArray(), card =>
        {
            Assert.Equal("Expired", card.GetProperty("status").GetString());
            Assert.Equal(expiresAt, card.GetProperty("expiresAt").GetDateTimeOffset());
            Assert.Equal(new DateTimeOffset(2028, 2, 29, 12, 0, 0, TimeSpan.Zero),
                card.GetProperty("issuedAt").GetDateTimeOffset());
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AccessIssuance_ShouldHideCards_WhenCallerDoesNotOwnTheOrder(bool retry)
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        using var otherBuyer = app.CreateClient();
        var (_, orderId, attemptId) = await StartPurchaseAsync(buyer);
        await AuthorizeAsync(otherBuyer);
        using var selected = await SelectAsync(buyer, attemptId, "Succeeded");
        selected.EnsureSuccessStatusCode();
        using var reconciled = await ReconcileAsync(buyer, attemptId);
        reconciled.EnsureSuccessStatusCode();

        // Act
        using var response = retry
            ? await otherBuyer.PostAsync($"/api/orders/{orderId}/issuance", null)
            : await otherBuyer.GetAsync($"/api/orders/{orderId}");

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.NotFound, "OrderNotFound");
    }

    [Fact]
    public async Task ListOrders_ShouldOmitIssuance_WhenTheOrderHasCards()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var (_, orderId, attemptId) = await StartPurchaseAsync(buyer);
        using var selected = await SelectAsync(buyer, attemptId, "Succeeded");
        selected.EnsureSuccessStatusCode();
        using var reconciled = await ReconcileAsync(buyer, attemptId);
        reconciled.EnsureSuccessStatusCode();

        // Act
        var orders = await buyer.GetFromJsonAsync<JsonElement[]>("/api/orders");

        // Assert
        var order = Assert.Single(orders!);
        Assert.Equal(orderId, order.GetProperty("orderId").GetGuid());
        Assert.False(order.TryGetProperty("issuance", out _));
    }

    [Fact]
    public async Task ReadOrder_ShouldShowOneUniqueCodePerUnit_WhenPaymentSucceeds()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        var (_, orderId, attemptId) = await StartPurchaseAsync(buyer);
        using var selected = await SelectAsync(buyer, attemptId, "Succeeded");
        selected.EnsureSuccessStatusCode();
        using var reconciled = await ReconcileAsync(buyer, attemptId);
        reconciled.EnsureSuccessStatusCode();

        // Act
        var order = await buyer.GetFromJsonAsync<JsonElement>($"/api/orders/{orderId}");

        // Assert
        var cards = order.GetProperty("issuance").GetProperty("cards").EnumerateArray().ToArray();
        Assert.Equal(2, cards.Length);
        Assert.All(cards, card =>
        {
            Assert.Equal(10_000L, card.GetProperty("amount").GetInt64());
            Assert.Equal('4', card.GetProperty("code").GetGuid().ToString()[14]);
        });
        Assert.NotEqual(cards[0].GetProperty("code").GetGuid(), cards[1].GetProperty("code").GetGuid());
    }

    [Fact]
    public async Task Reconcile_ShouldCaptureReadinessEmailWithoutCodes_WhenCardsAreIssuedInDevelopment()
    {
        // Arrange
        using var logs = new CaptureLogs();
        using var app = new GiftCardApplication(services => services.AddLogging(builder => builder.AddProvider(logs)),
            environment: "Development");
        using var buyer = app.CreateClient();
        var (_, orderId, attemptId) = await StartPurchaseAsync(buyer);
        var email = $"buyer-{Guid.NewGuid():N}@example.test";
        using var updated = await buyer.PutAsJsonAsync("/api/me/email", new { email });
        updated.EnsureSuccessStatusCode();
        using var selected = await SelectAsync(buyer, attemptId, "Succeeded");
        selected.EnsureSuccessStatusCode();

        // Act
        using var reconciled = await ReconcileAsync(buyer, attemptId);

        // Assert
        reconciled.EnsureSuccessStatusCode();
        var body = await reconciled.Content.ReadAsStringAsync();
        var order = await buyer.GetFromJsonAsync<JsonElement>($"/api/orders/{orderId}");
        var cards = order.GetProperty("issuance").GetProperty("cards");
        using var mailpit = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:18025") };
        var query = Uri.EscapeDataString($"to:{email}");
        var mailBody = await mailpit.GetStringAsync($"/view/latest.txt?query={query}");
        Assert.Contains($"http://localhost:5080/api/orders/{orderId}", mailBody);
        Assert.All(cards.EnumerateArray(), card =>
        {
            var code = card.GetProperty("code").GetGuid().ToString();
            Assert.DoesNotContain(code, body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(code, reconciled.Headers.ToString(), StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(code, mailBody, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(logs.Messages, message => message.Contains(code, StringComparison.OrdinalIgnoreCase));
        });
    }

    private static async Task<long> CountIssuedCardsAsync(GiftCardApplication app, Guid orderId)
    {
        var dataSource = app.Services.GetRequiredService<NpgsqlDataSource>();
        await using var command = dataSource.CreateCommand("""
            SELECT count(*) FROM gift_cards."GiftCards" WHERE "OrderId" = $1
            """);
        command.Parameters.Add(new() { Value = orderId });
        return Assert.IsType<long>(await command.ExecuteScalarAsync());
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
            services.Replace(ServiceDescriptor.Scoped<IPaymentAttempts>(provider => new FailPurchaseCommit(
                (IPaymentAttempts)ActivatorUtilities.CreateInstance(provider, original.ImplementationType!),
                provider.GetRequiredService<PurchasingDbContext>(),
                () => Interlocked.Exchange(ref failNextCommit, 0) == 1)));
        });
    }

    private static Task<HttpResponseMessage> SelectAsync(HttpClient client, Guid attemptId, string outcome) =>
        client.PostAsJsonAsync($"/api/simulation/payment-attempts/{attemptId}/result", new { outcome });

    private static async Task<(Guid CartId, Guid OrderId, Guid AttemptId)> StartPurchaseAsync(HttpClient buyer, string? username = null)
    {
        await AuthorizeAsync(buyer, username);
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

    private static async Task AuthorizeAsync(HttpClient buyer, string? username = null)
    {
        username ??= $"buyer-{Guid.NewGuid():N}";
        using var registration = await buyer.PostAsJsonAsync("/api/auth/register",
            new { username, password = "Example!Password123" });
        registration.EnsureSuccessStatusCode();
        await LoginAsync(buyer, username);
    }

    private static async Task LoginAsync(HttpClient buyer, string username)
    {
        using var login = await buyer.PostAsJsonAsync("/api/auth/login",
            new { username, password = "Example!Password123" });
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
        Assert.Equal(cartId, order.GetProperty("cartId").GetGuid());
        Assert.Equal(2, Assert.Single(order.GetProperty("items").EnumerateArray()).GetProperty("quantity").GetInt32());
        if (cartItemCount == 0)
        {
            using var deleted = await client.GetAsync($"/api/carts/{cartId}");
            await HttpAssertions.ErrorAsync(deleted, HttpStatusCode.NotFound, "CartNotFound");
            var carts = await client.GetFromJsonAsync<JsonElement[]>("/api/carts");
            Assert.DoesNotContain(carts!, listed => listed.GetProperty("cartId").GetGuid() == cartId);
            return;
        }

        var cart = await client.GetFromJsonAsync<JsonElement>($"/api/carts/{cartId}");
        Assert.Equal(paymentStatus != "Pending", cart.GetProperty("canEdit").GetBoolean());
        var items = cart.GetProperty("items");
        Assert.Equal(cartItemCount, items.GetArrayLength());
        Assert.Equal(2, items[0].GetProperty("quantity").GetInt32());
    }
}
