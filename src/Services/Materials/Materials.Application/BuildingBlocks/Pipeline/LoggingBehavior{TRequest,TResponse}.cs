using System.Diagnostics;
using Materials.Domain.BuildingBlocks;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Materials.Application.BuildingBlocks.Pipeline;

/// <summary>Pierwsze zachowanie potoku: czas obsługi żądania i kod porażki (bez danych żądania).</summary>
internal sealed partial class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result, IResultFactory<TResponse>
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        var started = Stopwatch.GetTimestamp();

        var response = await next(cancellationToken);

        var elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        if (response.IsSuccess)
        {
            LogRequestHandled(logger, requestName, elapsed);
        }
        else
        {
            LogRequestFailed(logger, requestName, response.Failure.Code, elapsed);
        }

        return response;
    }

    [LoggerMessage(100, LogLevel.Information, "Request {RequestName} handled in {ElapsedMs} ms")]
    private static partial void LogRequestHandled(ILogger logger, string requestName, double elapsedMs);

    [LoggerMessage(101, LogLevel.Warning, "Request {RequestName} failed with {ErrorCode} in {ElapsedMs} ms")]
    private static partial void LogRequestFailed(ILogger logger, string requestName, string errorCode, double elapsedMs);
}
