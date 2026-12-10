using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Common.Http;

// Turns a handler's Error into a ProblemDetails response (RFC 9457): title and the "code" extension are the
// stable error code, detail is the human message the frontend shows. CustomizeProblemDetails adds instance
// and traceId; it keeps this "code" because it only adds one when there is none.
public static class ErrorHttpExtensions
{
    /// <summary>
    /// A ProblemDetails response whose status comes from <see cref="Error.Type"/>: Validation 400, NotFound 404,
    /// Conflict 409, Forbidden 403, Unavailable 503, any other value 500.
    /// </summary>
    public static ProblemHttpResult ToProblem(this Error error)
    {
        var status = error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.Unavailable => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status500InternalServerError
        };

        return error.ToProblem(status);
    }

    /// <summary>
    /// A ProblemDetails response with an explicit <paramref name="statusCode"/>, for the endpoints whose status
    /// does not follow <see cref="Error.Type"/> (the auth endpoints answer 401 for a Validation error).
    /// </summary>
    public static ProblemHttpResult ToProblem(this Error error, int statusCode) =>
        TypedResults.Problem(
            detail: error.Message,
            statusCode: statusCode,
            title: error.Code,
            extensions: new Dictionary<string, object?> { ["code"] = error.Code });
}
