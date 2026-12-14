using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using GiftCardSystem.Identity.Contracts;
using GiftCardSystem.Loyalty.Infrastructure.Persistence;
using GiftCardSystem.Purchasing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GiftCardSystem.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class CartTests
{
    [Fact]
    public async Task Quote_ShouldReturnWholeTomanAmounts_WhenNoPointsAreChosen()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        await AuthorizeNewBuyerAsync(client);
        var cart = await CreateCartAsync(client);
        await SeedCartAsync(app, cart.CartId,
            new CartItemBody(Guid.NewGuid(), 10_000, 2),
            new CartItemBody(Guid.NewGuid(), 11_000, 3));

        // Act
        using var response = await client.PostAsJsonAsync($"/api/carts/{cart.CartId}/quote", new { points = 0 });

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new QuoteBody(53_000, 2_650, 0, 55_650), await response.Content.ReadFromJsonAsync<QuoteBody>());
    }

    [Fact]
    public async Task Quote_ShouldApplyDiscount_WhenFiftyTwoPointsAreChosenForTenThousandToman()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        var buyerId = await AuthorizeNewBuyerAsync(client);
        await SeedLoyaltyBalanceAsync(app, buyerId, balance: 60, reservedPoints: 8);
        var cart = await CreateCartAsync(client);
        await SeedCartAsync(app, cart.CartId, new CartItemBody(Guid.NewGuid(), 10_000, 1));

        // Act
        using var response = await client.PostAsJsonAsync($"/api/carts/{cart.CartId}/quote", new { points = 52 });

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new QuoteBody(10_000, 500, 5_200, 5_300), await response.Content.ReadFromJsonAsync<QuoteBody>());
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(52, 1)]
    public async Task Quote_ShouldReturnInsufficientPoints_WhenRequestedPointsExceedAvailablePoints(
        int balance, int reservedPoints)
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        var buyerId = await AuthorizeNewBuyerAsync(client);
        await SeedLoyaltyBalanceAsync(app, buyerId, balance, reservedPoints);
        var cart = await CreateCartAsync(client);
        await SeedCartAsync(app, cart.CartId, new CartItemBody(Guid.NewGuid(), 10_000, 1));

        // Act
        using var response = await client.PostAsJsonAsync($"/api/carts/{cart.CartId}/quote", new { points = 52 });

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.BadRequest, "InsufficientPoints");
    }

    [Theory]
    [InlineData(53)]
    [InlineData(int.MaxValue)]
    public async Task Quote_ShouldReturnDiscountCapExceeded_WhenDiscountIsOverTheCap(int points)
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        await AuthorizeNewBuyerAsync(client);
        var cart = await CreateCartAsync(client);
        await SeedCartAsync(app, cart.CartId, new CartItemBody(Guid.NewGuid(), 10_000, 1));

        // Act
        using var response = await client.PostAsJsonAsync($"/api/carts/{cart.CartId}/quote", new { points });

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.BadRequest, "DiscountCapExceeded");
    }

    [Theory]
    [InlineData("""{"points":-1}""", "InvalidPointCount")]
    [InlineData("""{"points":1.5}""", "InvalidRequest")]
    [InlineData("""{"points":"1"}""", "InvalidRequest")]
    [InlineData("""{"points":null}""", "InvalidRequest")]
    [InlineData("""{"points":2147483648}""", "InvalidRequest")]
    [InlineData("{}", "InvalidRequest")]
    public async Task Quote_ShouldReturnBadRequest_WhenPointCountIsInvalid(string body, string errorCode)
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        await AuthorizeNewBuyerAsync(client);
        var cart = await CreateCartAsync(client);
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        // Act
        using var response = await client.PostAsync($"/api/carts/{cart.CartId}/quote", content);

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.BadRequest, errorCode);
    }

    [Fact]
    public async Task Quote_ShouldReturnNotFound_WhenAnotherBuyerOwnsCart()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var owner = app.CreateClient();
        using var foreign = app.CreateClient();
        await AuthorizeNewBuyerAsync(owner);
        await AuthorizeNewBuyerAsync(foreign);
        var cart = await CreateCartAsync(owner);

        // Act
        using var response = await foreign.PostAsJsonAsync($"/api/carts/{cart.CartId}/quote", new { points = 53 });

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.NotFound, "CartNotFound");
    }

    [Fact]
    public async Task CreateCart_ShouldCreateOwnedCart_WhenBuyerIsAuthenticated()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        await AuthorizeNewBuyerAsync(client);
        // Act
        var first = await CreateCartAsync(client);

        // Assert
        Assert.True(first.CanEdit);
        Assert.Empty(first.Items);
        Assert.Equal(first.CartId, (await ReadCartAsync(client, first.CartId)).CartId);
    }

    [Fact]
    public async Task ListCarts_ShouldReturnOnlyOwnedCarts_WhenBuyerHasMultipleCarts()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        using var other = app.CreateClient();
        await AuthorizeNewBuyerAsync(buyer);
        await AuthorizeNewBuyerAsync(other);
        var first = await CreateCartAsync(buyer);
        var second = await CreateCartAsync(buyer);
        await CreateCartAsync(other);

        // Act
        var carts = await buyer.GetFromJsonAsync<CartBody[]>("/api/carts");

        // Assert
        Assert.Equal(2, carts!.Length);
        Assert.Contains(carts, cart => cart.CartId == first.CartId);
        Assert.Contains(carts, cart => cart.CartId == second.CartId);
    }

    [Fact]
    public async Task AddItem_ShouldCombineQuantity_WhenAmountAlreadyExists()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        await AuthorizeNewBuyerAsync(buyer);
        var cart = await CreateCartAsync(buyer);
        var item = new CartItemBody(Guid.NewGuid(), 10_000, 4);
        await SeedCartAsync(app, cart.CartId, item);

        // Act
        using var response = await buyer.PostAsJsonAsync($"/api/carts/{cart.CartId}/items",
            new { amount = 10_000, quantity = 2 });

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(item with { Quantity = 6 }, await response.Content.ReadFromJsonAsync<CartItemBody>());
        Assert.Equal(item with { Quantity = 6 }, Assert.Single((await ReadCartAsync(buyer, cart.CartId)).Items));
    }

    [Fact]
    public async Task AddItem_ShouldRejectInvalidAmount_WhenAmountIsOutsideCatalog()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        await AuthorizeNewBuyerAsync(client);
        var cart = await CreateCartAsync(client);
        var items = $"/api/carts/{cart.CartId}/items";

        // Act
        using var response = await client.PostAsJsonAsync(items, new { amount = 10_001, quantity = 1 });

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.BadRequest, "InvalidGiftCardAmount");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task AddItem_ShouldRejectQuantity_WhenQuantityIsNotPositive(int quantity)
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        await AuthorizeNewBuyerAsync(client);
        var cart = await CreateCartAsync(client);

        // Act
        using var response = await client.PostAsJsonAsync($"/api/carts/{cart.CartId}/items",
            new { amount = 10_000, quantity });

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.BadRequest, "InvalidQuantity");
    }

    [Fact]
    public async Task SetQuantity_ShouldReturnNotFound_WhenInvalidQuantityTargetsMissingCart()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        await AuthorizeNewBuyerAsync(buyer);
        var missingCartId = Guid.NewGuid();

        // Act
        using var response = await buyer.PutAsJsonAsync($"/api/carts/{missingCartId}/items/{Guid.NewGuid()}",
            new { quantity = 0 });

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.NotFound, "CartNotFound");
    }

    [Fact]
    public async Task AddItem_ShouldRejectQuantity_WhenQuantityExceedsCartLimit()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        await AuthorizeNewBuyerAsync(client);
        var cart = await CreateCartAsync(client);

        // Act
        using var response = await client.PostAsJsonAsync($"/api/carts/{cart.CartId}/items",
            new { amount = 10_000, quantity = 31 });

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.BadRequest, "CartQuantityLimitExceeded");
    }

    [Fact]
    public async Task AddItem_ShouldRejectQuantity_WhenTotalAcrossAmountsExceedsLimit()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        await AuthorizeNewBuyerAsync(client);
        var cart = await CreateCartAsync(client);
        var firstItem = new CartItemBody(Guid.NewGuid(), 10_000, 29);
        var secondItem = new CartItemBody(Guid.NewGuid(), 20_000, 1);
        await SeedCartAsync(app, cart.CartId, firstItem, secondItem);

        // Act
        using var response = await client.PostAsJsonAsync($"/api/carts/{cart.CartId}/items",
            new { amount = 30_000, quantity = 1 });

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.BadRequest, "CartQuantityLimitExceeded");
    }

    [Fact]
    public async Task SetQuantity_ShouldRejectQuantity_WhenTotalExceedsCartLimit()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        await AuthorizeNewBuyerAsync(buyer);
        var cart = await CreateCartAsync(buyer);
        var item = new CartItemBody(Guid.NewGuid(), 10_000, 29);
        var otherItem = new CartItemBody(Guid.NewGuid(), 20_000, 1);
        await SeedCartAsync(app, cart.CartId, item, otherItem);

        // Act
        using var response = await buyer.PutAsJsonAsync($"/api/carts/{cart.CartId}/items/{item.ItemId}",
            new { quantity = 30 });

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.BadRequest, "CartQuantityLimitExceeded");
    }

    [Fact]
    public async Task SetQuantity_ShouldRejectQuantity_WhenQuantityIsNotPositive()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        await AuthorizeNewBuyerAsync(buyer);
        var cart = await CreateCartAsync(buyer);
        var item = new CartItemBody(Guid.NewGuid(), 10_000, 1);
        await SeedCartAsync(app, cart.CartId, item);

        // Act
        using var response = await buyer.PutAsJsonAsync($"/api/carts/{cart.CartId}/items/{item.ItemId}",
            new { quantity = -1 });

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.BadRequest, "InvalidQuantity");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public async Task SetQuantity_ShouldUpdateQuantity_WhenQuantityIsValid(int quantity)
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        await AuthorizeNewBuyerAsync(buyer);
        var cart = await CreateCartAsync(buyer);
        var item = new CartItemBody(Guid.NewGuid(), 10_000, 2);
        await SeedCartAsync(app, cart.CartId, item);

        // Act
        using var response = await buyer.PutAsJsonAsync($"/api/carts/{cart.CartId}/items/{item.ItemId}",
            new { quantity });

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(item with { Quantity = quantity }, Assert.Single((await ReadCartAsync(buyer, cart.CartId)).Items));
    }

    [Fact]
    public async Task RemoveItem_ShouldRemoveItem_WhenItemExists()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        await AuthorizeNewBuyerAsync(buyer);
        var cart = await CreateCartAsync(buyer);
        var item = new CartItemBody(Guid.NewGuid(), 10_000, 2);
        await SeedCartAsync(app, cart.CartId, item);

        // Act
        using var response = await buyer.DeleteAsync($"/api/carts/{cart.CartId}/items/{item.ItemId}");

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty((await ReadCartAsync(buyer, cart.CartId)).Items);
    }

    [Fact]
    public async Task AddItem_ShouldReturnNotFound_WhenAnotherBuyerOwnsCart()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var owner = app.CreateClient();
        using var foreign = app.CreateClient();
        await AuthorizeNewBuyerAsync(owner);
        await AuthorizeNewBuyerAsync(foreign);
        var cart = await CreateCartAsync(owner);

        // Act
        using var response = await foreign.PostAsJsonAsync($"/api/carts/{cart.CartId}/items",
            new { amount = 10_001, quantity = 0 });

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.NotFound, "CartNotFound");
    }

    [Fact]
    public async Task ReadCart_ShouldReturnNotFound_WhenAnotherBuyerOwnsCart()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var owner = app.CreateClient();
        using var foreign = app.CreateClient();
        await AuthorizeNewBuyerAsync(owner);
        await AuthorizeNewBuyerAsync(foreign);
        var cart = await CreateCartAsync(owner);

        // Act
        using var response = await foreign.GetAsync($"/api/carts/{cart.CartId}");

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.NotFound, "CartNotFound");
    }

    [Fact]
    public async Task SetQuantity_ShouldReturnNotFound_WhenAnotherBuyerOwnsCart()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var owner = app.CreateClient();
        using var foreign = app.CreateClient();
        await AuthorizeNewBuyerAsync(owner);
        await AuthorizeNewBuyerAsync(foreign);
        var cart = await CreateCartAsync(owner);
        var item = new CartItemBody(Guid.NewGuid(), 10_000, 1);
        await SeedCartAsync(app, cart.CartId, item);

        // Act
        using var response = await foreign.PutAsJsonAsync($"/api/carts/{cart.CartId}/items/{item.ItemId}",
            new { quantity = 0 });

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.NotFound, "CartNotFound");
    }

    [Fact]
    public async Task RemoveItem_ShouldReturnNotFound_WhenAnotherBuyerOwnsCart()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var owner = app.CreateClient();
        using var foreign = app.CreateClient();
        await AuthorizeNewBuyerAsync(owner);
        await AuthorizeNewBuyerAsync(foreign);
        var cart = await CreateCartAsync(owner);
        var item = new CartItemBody(Guid.NewGuid(), 10_000, 1);
        await SeedCartAsync(app, cart.CartId, item);

        // Act
        using var response = await foreign.DeleteAsync($"/api/carts/{cart.CartId}/items/{item.ItemId}");

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.NotFound, "CartNotFound");
    }

    [Fact]
    public async Task RemoveItem_ShouldReturnNotFound_WhenItemBelongsToAnotherCart()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        await AuthorizeNewBuyerAsync(buyer);
        var cart = await CreateCartAsync(buyer);
        var otherCart = await CreateCartAsync(buyer);
        var item = new CartItemBody(Guid.NewGuid(), 10_000, 1);
        await SeedCartAsync(app, otherCart.CartId, item);

        // Act
        using var response = await buyer.DeleteAsync($"/api/carts/{cart.CartId}/items/{item.ItemId}");

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.NotFound, "CartItemNotFound");
    }

    [Fact]
    public async Task AddItem_ShouldRejectInvalidRequest_WhenQuantityIsFractional()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        await AuthorizeNewBuyerAsync(buyer);
        var cart = await CreateCartAsync(buyer);

        // Act
        using var response = await buyer.PostAsJsonAsync($"/api/carts/{cart.CartId}/items",
            new { amount = 10_000, quantity = 1.5 });

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.BadRequest, "InvalidRequest");
    }

    [Fact]
    public async Task AddItem_ShouldRejectInvalidRequest_WhenAmountIsSentAsString()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        await AuthorizeNewBuyerAsync(buyer);
        var cart = await CreateCartAsync(buyer);

        // Act
        using var response = await buyer.PostAsJsonAsync($"/api/carts/{cart.CartId}/items",
            new { amount = "10000", quantity = 1 });

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.BadRequest, "InvalidRequest");
    }

    [Fact]
    public async Task AddItem_ShouldRejectConcurrentOverflow_WhenAddsWouldExceedLimit()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        await AuthorizeNewBuyerAsync(client);
        var cart = await CreateCartAsync(client);
        var existingItem = new CartItemBody(Guid.NewGuid(), 10_000, 29);
        await SeedCartAsync(app, cart.CartId, existingItem);

        // Act
        var responses = await Task.WhenAll(
            client.PostAsJsonAsync($"/api/carts/{cart.CartId}/items", new { amount = 10_000, quantity = 1 }),
            client.PostAsJsonAsync($"/api/carts/{cart.CartId}/items", new { amount = 20_000, quantity = 1 }));

        // Assert
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        var rejected = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.BadRequest);
        await HttpAssertions.ErrorAsync(rejected, HttpStatusCode.BadRequest, "CartQuantityLimitExceeded");
        Assert.Equal(30, (await ReadCartAsync(client, cart.CartId)).Items.Sum(item => item.Quantity));
    }

    private static async Task<CartBody> CreateCartAsync(HttpClient client)
    {
        using var response = await client.PostAsync("/api/carts", null);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var cart = (await response.Content.ReadFromJsonAsync<CartBody>())!;
        Assert.NotEqual(Guid.Empty, cart.CartId);
        Assert.Equal($"/api/carts/{cart.CartId}", response.Headers.Location?.AbsolutePath);
        return cart;
    }

    private static async Task<CartBody> ReadCartAsync(HttpClient client, Guid cartId) =>
        (await client.GetFromJsonAsync<CartBody>($"/api/carts/{cartId}"))!;

    private static async Task SeedCartAsync(GiftCardApplication app, Guid cartId, params CartItemBody[] items)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PurchasingDbContext>();
        await database.CartItems.AddRangeAsync(items.Select(item => new CartItemRow
        {
            CartId = cartId,
            ItemId = item.ItemId,
            Amount = item.Amount,
            Quantity = item.Quantity
        }));
        await database.SaveChangesAsync();
    }

    private static async Task SeedLoyaltyBalanceAsync(GiftCardApplication app, Guid userId, int balance, int reservedPoints)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<LoyaltyDbContext>();
        await database.Accounts.Where(account => account.UserId == userId).ExecuteUpdateAsync(update => update
            .SetProperty(account => account.Balance, balance)
            .SetProperty(account => account.ReservedPoints, reservedPoints));
    }

    private static async Task<Guid> AuthorizeNewBuyerAsync(HttpClient client)
    {
        var credentials = new { username = $"buyer-{Guid.NewGuid():N}", password = "Example!Password123" };
        using var registered = await client.PostAsJsonAsync("/api/auth/register", credentials);
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        var user = (await registered.Content.ReadFromJsonAsync<UserInfo>())!;
        using var login = await client.PostAsJsonAsync("/api/auth/login", credentials);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = (await login.Content.ReadFromJsonAsync<TokenBody>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        return user.UserId;
    }

    private sealed record CartBody(Guid CartId, bool CanEdit, CartItemBody[] Items);
    private sealed record CartItemBody(Guid ItemId, int Amount, int Quantity);
    private sealed record QuoteBody(long CardTotal, long Fee, long Discount, long PayableAmount);
    private sealed record TokenBody(string AccessToken);
}
