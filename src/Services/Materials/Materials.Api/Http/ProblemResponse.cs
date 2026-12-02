namespace Materials.Api.Http;

public sealed class ProblemResponse
{
    public string? Type { get; init; }

    public string? Title { get; init; }

    public required int Status { get; init; }

    public string? Detail { get; init; }

    public string? Instance { get; init; }

    public required string Code { get; init; }

    public string? TraceId { get; init; }

    public IReadOnlyList<ApiError>? Errors { get; init; }
}
