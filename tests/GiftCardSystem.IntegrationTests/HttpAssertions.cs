using System.Net;
using System.Net.Http.Json;

namespace GiftCardSystem.IntegrationTests;

internal static class HttpAssertions
{
    public static async Task ErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ErrorBody>();
        Assert.Equal(code, body?.Code);
        Assert.False(string.IsNullOrWhiteSpace(body?.Message));
    }

    private sealed record ErrorBody(string Code, string Message);
}
