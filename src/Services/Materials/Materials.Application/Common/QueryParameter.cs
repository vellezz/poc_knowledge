using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Common;

public static class QueryParameter
{
    public static Result<T?> Optional<T>(string? text, string name, Func<string?, string, Result<T>> create)
        where T : struct
    {
        if (text is null) return Result<T?>.Success(null);
        if (!create(text, name).TryGetValue(out var value, out var failure)) return failure;
        return value;
    }
}
