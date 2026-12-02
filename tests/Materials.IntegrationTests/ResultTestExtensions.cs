using Materials.Domain.BuildingBlocks;

namespace Materials.IntegrationTests;

internal static class ResultTestExtensions
{
    public static T Ok<T>(this Result<T> result)
        => result.TryGetValue(out var value, out var failure) ? value : throw new InvalidOperationException($"Expected success, got {failure.Code}.");
}
