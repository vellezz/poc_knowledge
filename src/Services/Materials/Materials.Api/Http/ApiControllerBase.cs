using Materials.Domain.BuildingBlocks;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Http;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected IResult Problem(Failure failure)
    {
        var status = failure.Kind switch
        {
            FailureKind.Validation => StatusCodes.Status422UnprocessableEntity,
            FailureKind.NotFound => StatusCodes.Status404NotFound,
            FailureKind.Conflict => StatusCodes.Status409Conflict,
            FailureKind.Forbidden => StatusCodes.Status403Forbidden,
            FailureKind.Unauthorized => StatusCodes.Status401Unauthorized,
            FailureKind.BadRequest => StatusCodes.Status400BadRequest,
            FailureKind.Unavailable => StatusCodes.Status503ServiceUnavailable,
            _ => throw new ArgumentOutOfRangeException(nameof(failure), failure.Kind, "Nieznany rodzaj porażki."),
        };
        if (failure.Kind == FailureKind.Unavailable) Response.Headers.RetryAfter = "1";

        var problem = new ProblemDetails { Status = status, Detail = failure.Message };
        problem.Extensions["code"] = failure.Code;
        if (failure.Kind == FailureKind.Validation || failure.Errors.Count > 0) problem.Extensions["errors"] = failure.Errors;
        foreach (var (key, value) in failure.Details ?? new Dictionary<string, object>()) problem.Extensions[key] = value;
        return TypedResults.Problem(problem);
    }
}
