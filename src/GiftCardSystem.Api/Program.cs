using GiftCardSystem.Api.Composition;
using GiftCardSystem.Api.Endpoints.Accounts;
using GiftCardSystem.Api.Endpoints.Authentication;
using GiftCardSystem.Api.Endpoints.Catalog;
using GiftCardSystem.Api.Endpoints.Carts;
using GiftCardSystem.Api.Endpoints.Common;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGiftCardSystem();

var app = builder.Build();
await app.ApplyModuleMigrationsAsync();

app.UseApiErrors();
app.UseAuthentication();
app.UseAuthorization();
app.MapAuthenticationEndpoints();
app.MapAccountEndpoints();
app.MapCatalogEndpoints();
app.MapCartEndpoints();
app.UseApiDocumentation();

await app.RunAsync();

public partial class Program;
