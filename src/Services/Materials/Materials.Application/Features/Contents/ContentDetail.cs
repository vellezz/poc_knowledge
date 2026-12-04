using Materials.Application.Features.Contents.GetContent;

namespace Materials.Application.Features.Contents;

public sealed record ContentDetail(
    Guid Id, string Slug, string Type, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<ContentVersionSummary> Versions);
