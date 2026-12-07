using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Net.Http.Headers;
using Polly.Timeout;
using Refit;

namespace Admin.Bff;

public sealed class DownstreamExceptionFilter(ProblemDetailsFactory problemDetails) : IExceptionFilter
{
    private static readonly string[] RelayedHeaders = [HeaderNames.RetryAfter, HeaderNames.WWWAuthenticate];

    public void OnException(ExceptionContext context)
    {
        if (context.Exception is ApiException answer)
        {
            foreach (var name in RelayedHeaders)
            {
                if (answer.Headers.TryGetValues(name, out var values))
                    context.HttpContext.Response.Headers[name] = values.ToArray();
            }

            context.Result = new ContentResult
            {
                StatusCode = (int)answer.StatusCode,
                Content = answer.Content,
                ContentType = answer.ContentHeaders?.ContentType?.ToString(),
            };
            return;
        }

        // A relayed body is sent with the plain HttpClient, so a lost registry shows up as HttpRequestException there.
        if (context.Exception is not (ApiRequestException or HttpRequestException))
            return;

        var status = context.Exception.InnerException is TimeoutRejectedException
            ? StatusCodes.Status504GatewayTimeout
            : StatusCodes.Status503ServiceUnavailable;
        context.Result = new ObjectResult(problemDetails.CreateProblemDetails(context.HttpContext, status)) { StatusCode = status };
    }
}
