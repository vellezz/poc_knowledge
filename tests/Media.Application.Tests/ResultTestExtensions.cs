namespace Media.Application.Tests;

internal static class ResultTestExtensions
{
    public static T Ok<T>(this Result<T> result)
        => result.TryGetValue(out var value, out var failure) ? value : throw new InvalidOperationException($"Expected success, got {failure.Code}: {failure.Message}");

    public static void Ok(this Result result)
    {
        if (result.TryGetFailure(out var failure)) throw new InvalidOperationException($"Expected success, got {failure.Code}: {failure.Message}");
    }

    public static Failure Failed<T>(this Result<T> result)
        => result.TryGetValue(out _, out var failure) ? throw new InvalidOperationException("Expected a failure.") : failure;

    public static Failure Failed(this Result result)
        => result.TryGetFailure(out var failure) ? failure : throw new InvalidOperationException("Expected a failure.");
}
