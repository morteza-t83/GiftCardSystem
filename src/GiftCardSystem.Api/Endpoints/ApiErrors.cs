using Microsoft.AspNetCore.Diagnostics;

namespace GiftCardSystem.Api.Endpoints;

internal static class ApiErrors
{
    public static IResult Result(int status, string code, string message) =>
        Results.Json(new ApiError(code, message), statusCode: status);

    public static void UseApiErrors(this WebApplication app)
    {
        app.UseExceptionHandler(handler => handler.Run(async context =>
        {
            var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
            context.Response.StatusCode = exception is BadHttpRequestException badRequest
                ? badRequest.StatusCode
                : StatusCodes.Status500InternalServerError;
            await WriteAsync(context);
        }));
        app.UseStatusCodePages(status => WriteAsync(status.HttpContext));
    }

    private static Task WriteAsync(HttpContext context) => context.Response.WriteAsJsonAsync(
        context.Response.StatusCode switch
        {
            400 => new ApiError("InvalidRequest", "The request is invalid."),
            401 => new ApiError("AuthenticationRequired", "A valid bearer token is required."),
            404 => new ApiError("NotFound", "The resource was not found."),
            405 => new ApiError("MethodNotAllowed", "This method is not allowed for the resource."),
            415 => new ApiError("UnsupportedMediaType", "Send the request body as JSON."),
            500 => new ApiError("UnexpectedError", "An unexpected error occurred."),
            _ => new ApiError("RequestFailed", "The request could not be completed.")
        });

    private sealed record ApiError(string Code, string Message);
}
