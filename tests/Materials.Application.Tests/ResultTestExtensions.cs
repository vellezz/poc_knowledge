using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Tests;

internal static class ResultTestExtensions
{
    /// <summary>The success value; a failure fails the test with its code.</summary>
    public static T Ok<T>(this Result<T> result)
        => result.TryGetValue(out var value, out var failure) ? value : throw new InvalidOperationException($"Expected success, got {failure.Code}.");
}
