namespace Materials.Application.Features.Reading;

public sealed record ListPosition(ReaderSort Sort, DateTimeOffset PublishedAt, string Title, Guid VersionId);
