namespace GiftCardSystem.Api.Endpoints.Common;

internal static class RequestValidationExtensions
{
    public static RouteHandlerBuilder ValidateRequest<T>(this RouteHandlerBuilder route, Func<T, IResult?> validate)
        where T : class =>
        route.ValidateRequest<T>((request, _) => ValueTask.FromResult(validate(request)));

    public static RouteHandlerBuilder ValidateRequest<T>(this RouteHandlerBuilder route,
        Func<T, EndpointFilterInvocationContext, ValueTask<IResult?>> validate)
        where T : class =>
        route.AddEndpointFilter(async (context, next) =>
        {
            if (context.HttpContext.Response.StatusCode >= 400)
            {
                return await next(context);
            }

            var request = context.Arguments.OfType<T>().SingleOrDefault();
            var failure = request is null ? ApiErrors.InvalidRequest() : await validate(request, context);
            return failure ?? await next(context);
        });
}
