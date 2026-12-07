namespace Media.Domain.Tests;

internal static class ResultTestExtensions
{
    public static T Ok<T>(this Result<T> result)
        => result.TryGetValue(out var value, out var failure) ? value : throw new InvalidOperationException($"Expected success, got {failure.Code}.");

    public static Failure Failed<T>(this Result<T> result)
        => result.TryGetValue(out _, out var failure) ? throw new InvalidOperationException("Expected a failure.") : failure;

    public static Failure Failed(this Result result)
        => result.TryGetFailure(out var failure) ? failure : throw new InvalidOperationException("Expected a failure.");
}
