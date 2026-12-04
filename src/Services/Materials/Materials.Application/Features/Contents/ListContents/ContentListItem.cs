namespace Materials.Application.Features.Contents.ListContents;

public sealed record ContentListItem(
    Guid Id, string Slug, string Type, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<ContentListVersion> Versions);
