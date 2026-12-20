namespace Materials.Application.Features.Contents.ListContents;

public sealed record ContentListItem(
    Guid Id, string Type, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<ContentListVersion> Versions, string? LastActor);
