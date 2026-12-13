namespace GiftCardSystem.Api.Endpoints.Validation;

internal static class RequestValidationExtensions
{
    public static RouteHandlerBuilder ValidateRequest<T>(this RouteHandlerBuilder route, Func<T, IResult?> validate)
        where T : class =>
        route.AddEndpointFilter((context, next) =>
        {
            if (context.HttpContext.Response.StatusCode >= 400)
            {
                return next(context);
            }

            var request = context.Arguments.OfType<T>().SingleOrDefault();
            var failure = request is null ? ApiErrors.InvalidRequest() : validate(request);
            return failure is null ? next(context) : ValueTask.FromResult<object?>(failure);
        });
}
