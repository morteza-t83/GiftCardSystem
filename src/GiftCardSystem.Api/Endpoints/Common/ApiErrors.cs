using GiftCardSystem.Identity.Contracts;
using Microsoft.AspNetCore.Diagnostics;

namespace GiftCardSystem.Api.Endpoints.Common;

internal static class ApiErrors
{
    private static readonly ApiError InvalidRequestError = new("InvalidRequest", "The request is invalid.");

    public static IResult Result(int status, string code, string message) =>
        Results.Json(new ApiError(code, message), statusCode: status);

    public static IResult ToHttpResult(this AccountError error) =>
        Result(error.Code switch
        {
            "UserNotFound" => 404,
            "DuplicateUsername" or "AccountChanged" => 409,
            _ => 400
        }, error.Code, error.Message);

    public static RouteHandlerBuilder ProducesErrors(this RouteHandlerBuilder route, params int[] statusCodes)
    {
        foreach (var statusCode in statusCodes)
        {
            route.Produces<ApiError>(statusCode);
        }

        return route;
    }

    public static IResult InvalidRequest() => Results.Json(InvalidRequestError, statusCode: 400);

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
            400 => InvalidRequestError,
            401 => new ApiError("AuthenticationRequired", "A valid bearer token is required."),
            404 => new ApiError("NotFound", "The resource was not found."),
            405 => new ApiError("MethodNotAllowed", "This method is not allowed for the resource."),
            415 => new ApiError("UnsupportedMediaType", "Send the request body as JSON."),
            500 => new ApiError("UnexpectedError", "An unexpected error occurred."),
            _ => new ApiError("RequestFailed", "The request could not be completed.")
        });
}
