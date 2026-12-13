using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace GiftCardSystem.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class CartTests
{
    [Fact]
    public async Task Buyer_can_create_list_and_read_independent_carts()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        // Act
        using var unauthenticated = await client.PostAsync("/api/carts", null);
        await HttpAssertions.ErrorAsync(unauthenticated, HttpStatusCode.Unauthorized, "AuthenticationRequired");
        await AuthorizeNewBuyerAsync(client);

        var first = await CreateCartAsync(client);
        var second = await CreateCartAsync(client);

        // Assert
        Assert.NotEqual(first.CartId, second.CartId);
        Assert.True(first.CanEdit);
        Assert.Empty(first.Items);
        var carts = await client.GetFromJsonAsync<CartBody[]>("/api/carts");
        Assert.Equal(2, carts!.Length);
        Assert.Contains(carts, cart => cart.CartId == first.CartId);
        Assert.Contains(carts, cart => cart.CartId == second.CartId);
        Assert.Equal(first.CartId, (await ReadCartAsync(client, first.CartId)).CartId);

        await AuthorizeNewBuyerAsync(client);
        Assert.Empty((await client.GetFromJsonAsync<CartBody[]>("/api/carts"))!);
        using var foreign = await client.GetAsync($"/api/carts/{first.CartId}");
        await HttpAssertions.ErrorAsync(foreign, HttpStatusCode.NotFound, "CartNotFound");
    }

    [Fact]
    public async Task Item_changes_combine_amounts_and_preserve_other_carts()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var buyer = app.CreateClient();
        using var foreign = app.CreateClient();
        await AuthorizeNewBuyerAsync(buyer);
        await AuthorizeNewBuyerAsync(foreign);
        var first = await CreateCartAsync(buyer);
        var second = await CreateCartAsync(buyer);
        // Act
        var firstItems = $"/api/carts/{first.CartId}/items";
        var secondItems = $"/api/carts/{second.CartId}/items";
        var untouched = await AddAsync(buyer, secondItems, 10_000, 1);
        var added = await AddAsync(buyer, firstItems, 10_000, 2);
        var combined = await AddAsync(buyer, firstItems, 10_000, 3, expectedQuantity: 5);
        // Assert
        Assert.Equal(added with { Quantity = 5 }, combined);
        Assert.Equal(combined, Assert.Single((await ReadCartAsync(buyer, first.CartId)).Items));

        var firstItem = $"{firstItems}/{added.ItemId}";
        using var foreignAdd = await foreign.PostAsJsonAsync(firstItems, new { amount = 10_000, quantity = 1 });
        await HttpAssertions.ErrorAsync(foreignAdd, HttpStatusCode.NotFound, "CartNotFound");
        using var foreignInvalidAmount = await foreign.PostAsJsonAsync(firstItems, new { amount = 10_001, quantity = 1 });
        await HttpAssertions.ErrorAsync(foreignInvalidAmount, HttpStatusCode.NotFound, "CartNotFound");
        using var foreignSet = await foreign.PutAsJsonAsync(firstItem, new { quantity = 1 });
        await HttpAssertions.ErrorAsync(foreignSet, HttpStatusCode.NotFound, "CartNotFound");
        using var foreignInvalidQuantity = await foreign.PutAsJsonAsync(firstItem, new { quantity = 0 });
        await HttpAssertions.ErrorAsync(foreignInvalidQuantity, HttpStatusCode.NotFound, "CartNotFound");
        using var foreignRemove = await foreign.DeleteAsync(firstItem);
        await HttpAssertions.ErrorAsync(foreignRemove, HttpStatusCode.NotFound, "CartNotFound");
        using var wrongCart = await buyer.DeleteAsync($"{firstItems}/{untouched.ItemId}");
        await HttpAssertions.ErrorAsync(wrongCart, HttpStatusCode.NotFound, "CartItemNotFound");

        using var updated = await buyer.PutAsJsonAsync(firstItem, new { quantity = 4 });
        Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);
        Assert.Equal(added with { Quantity = 4 }, Assert.Single((await ReadCartAsync(buyer, first.CartId)).Items));
        using var removed = await buyer.DeleteAsync(firstItem);
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Empty((await ReadCartAsync(buyer, first.CartId)).Items);
        var replacement = await AddAsync(buyer, firstItems, 20_000, 4);
        Assert.Equal(replacement, Assert.Single((await ReadCartAsync(buyer, first.CartId)).Items));
        Assert.Equal(untouched, Assert.Single((await ReadCartAsync(buyer, second.CartId)).Items));
    }

    [Fact]
    public async Task Cart_rejects_bad_input_and_totals_over_thirty()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        await AuthorizeNewBuyerAsync(client);
        var cart = await CreateCartAsync(client);
        var items = $"/api/carts/{cart.CartId}/items";

        // Act
        using var invalidAmount = await client.PostAsJsonAsync(items, new { amount = 10_001, quantity = 1 });
        await HttpAssertions.ErrorAsync(invalidAmount, HttpStatusCode.BadRequest, "InvalidGiftCardAmount");
        using var zeroQuantity = await client.PostAsJsonAsync(items, new { amount = 10_000, quantity = 0 });
        await HttpAssertions.ErrorAsync(zeroQuantity, HttpStatusCode.BadRequest, "InvalidQuantity");
        using var fractionalQuantity = await client.PostAsJsonAsync(items, new { amount = 10_000, quantity = 1.5 });
        await HttpAssertions.ErrorAsync(fractionalQuantity, HttpStatusCode.BadRequest, "InvalidRequest");
        using var quotedAmount = await client.PostAsJsonAsync(items, new { amount = "10000", quantity = 1 });
        await HttpAssertions.ErrorAsync(quotedAmount, HttpStatusCode.BadRequest, "InvalidRequest");
        using var tooMany = await client.PostAsJsonAsync(items, new { amount = 10_000, quantity = 31 });
        await HttpAssertions.ErrorAsync(tooMany, HttpStatusCode.BadRequest, "CartQuantityLimitExceeded");

        var first = await AddAsync(client, items, 10_000, 29);
        await AddAsync(client, items, 20_000, 1);
        using var addOverflow = await client.PostAsJsonAsync(items, new { amount = 30_000, quantity = 1 });
        await HttpAssertions.ErrorAsync(addOverflow, HttpStatusCode.BadRequest, "CartQuantityLimitExceeded");
        using var updateOverflow = await client.PutAsJsonAsync($"{items}/{first.ItemId}", new { quantity = 30 });
        await HttpAssertions.ErrorAsync(updateOverflow, HttpStatusCode.BadRequest, "CartQuantityLimitExceeded");
        using var negativeUpdate = await client.PutAsJsonAsync($"{items}/{first.ItemId}", new { quantity = -1 });
        await HttpAssertions.ErrorAsync(negativeUpdate, HttpStatusCode.BadRequest, "InvalidQuantity");
        using var quotedUpdate = await client.PutAsJsonAsync($"{items}/{first.ItemId}", new { quantity = "1" });
        await HttpAssertions.ErrorAsync(quotedUpdate, HttpStatusCode.BadRequest, "InvalidRequest");

        // Assert
        Assert.Equal(new[] { 29, 1 }, (await ReadCartAsync(client, cart.CartId)).Items.Select(item => item.Quantity));
    }

    [Fact]
    public async Task Concurrent_adds_to_the_same_cart_share_the_quantity_limit()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        await AuthorizeNewBuyerAsync(client);
        var cart = await CreateCartAsync(client);
        var items = $"/api/carts/{cart.CartId}/items";
        await AddAsync(client, items, 10_000, 29);

        // Act
        var responses = await Task.WhenAll(
            client.PostAsJsonAsync(items, new { amount = 10_000, quantity = 1 }),
            client.PostAsJsonAsync(items, new { amount = 20_000, quantity = 1 }));
        using var first = responses[0];
        using var second = responses[1];
        // Assert
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        await HttpAssertions.ErrorAsync(Assert.Single(responses, response => response.StatusCode == HttpStatusCode.BadRequest),
            HttpStatusCode.BadRequest, "CartQuantityLimitExceeded");
        Assert.Equal(30, (await ReadCartAsync(client, cart.CartId)).Items.Sum(item => item.Quantity));
    }

    private static async Task<CartItemBody> AddAsync(HttpClient client, string path, int amount, int quantity,
        int? expectedQuantity = null)
    {
        using var response = await client.PostAsJsonAsync(path, new { amount, quantity });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var item = (await response.Content.ReadFromJsonAsync<CartItemBody>())!;
        Assert.NotEqual(Guid.Empty, item.ItemId);
        Assert.Equal(amount, item.Amount);
        Assert.Equal(expectedQuantity ?? quantity, item.Quantity);
        return item;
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

    private static async Task AuthorizeNewBuyerAsync(HttpClient client)
    {
        var credentials = new { username = $"buyer-{Guid.NewGuid():N}", password = "Example!Password123" };
        using var registered = await client.PostAsJsonAsync("/api/auth/register", credentials);
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        using var login = await client.PostAsJsonAsync("/api/auth/login", credentials);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = (await login.Content.ReadFromJsonAsync<TokenBody>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
    }

    private sealed record CartBody(Guid CartId, bool CanEdit, CartItemBody[] Items);
    private sealed record CartItemBody(Guid ItemId, int Amount, int Quantity);
    private sealed record TokenBody(string AccessToken);
}
