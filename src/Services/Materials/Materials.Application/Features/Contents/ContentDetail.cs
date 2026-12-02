using Materials.Application.Features.Contents.GetContent;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Contents;

[ContractName("ContentsContentDetail")]
public sealed record ContentDetail(
    Guid Id, string Slug, string Type, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<ContentVersionSummary> Versions);
