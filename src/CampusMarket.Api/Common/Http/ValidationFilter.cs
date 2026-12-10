using CampusMarket.Api.Common.Validation;

namespace CampusMarket.Api.Common.Http;

// Checks the shape of the request (IValidatable) before the endpoint runs and answers 400 ValidationProblem
// when it is wrong, so the handler only sees well-formed requests. Business rules stay in the domain.
// Use: .AddEndpointFilter<ValidationFilter<CreateSomethingRequest>>().
public sealed class ValidationFilter<TRequest> : IEndpointFilter where TRequest : class, IValidatable
{
    /// <summary>
    /// No <typeparamref name="TRequest"/> argument: 400 with a "body" error. Validation errors: 400 with them.
    /// Otherwise the endpoint runs.
    /// </summary>
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var request = context.Arguments.OfType<TRequest>().FirstOrDefault();

        // Rare in minimal APIs: a missing required body already fails binding (BadHttpRequestException, 400
        // Request.Invalid) before filters run. Kept for optional bodies.
        if (request is null)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["body"] = ["Request body is missing or invalid."]
            });
        }

        var errors = request.Validate();

        if (errors.Count > 0)
            return TypedResults.ValidationProblem(errors);

        return await next(context);
    }
}
