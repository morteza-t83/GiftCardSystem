using GiftCardSystem.Api.Composition;
using GiftCardSystem.Api.Endpoints;
using GiftCardSystem.Api.OpenApi;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGiftCardSystem();

var app = builder.Build();
await app.ApplyModuleMigrationsAsync();

app.UseApiErrors();
app.UseAuthentication();
app.UseAuthorization();
app.MapAccountEndpoints();
app.UseApiDocumentation();

await app.RunAsync();

public partial class Program;
