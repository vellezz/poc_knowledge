using Materials.Domain.BuildingBlocks;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Http;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected IResult Problem(Failure failure)
    {
        if (failure.Kind == FailureKind.Unavailable)
        {
            Response.Headers.RetryAfter = "1";
        }

        var extensions = new Dictionary<string, object?> { ["code"] = failure.Code };
        if (failure.Errors.Count > 0)
        {
            extensions["errors"] = failure.Errors;
        }

        foreach (var (key, value) in failure.Details)
        {
            extensions[key] = value;
        }

        return TypedResults.Problem(detail: failure.Message, statusCode: StatusCodeOf(failure.Kind), extensions: extensions);
    }

    private static int StatusCodeOf(FailureKind kind)
    {
        return kind switch
        {
            FailureKind.Validation => StatusCodes.Status422UnprocessableEntity,
            FailureKind.NotFound => StatusCodes.Status404NotFound,
            FailureKind.Conflict => StatusCodes.Status409Conflict,
            FailureKind.Forbidden => StatusCodes.Status403Forbidden,
            FailureKind.Unauthorized => StatusCodes.Status401Unauthorized,
            FailureKind.BadRequest => StatusCodes.Status400BadRequest,
            FailureKind.Unavailable => StatusCodes.Status503ServiceUnavailable,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };
    }
}
