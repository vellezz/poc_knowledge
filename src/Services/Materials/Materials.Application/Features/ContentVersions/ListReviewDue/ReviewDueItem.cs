namespace Materials.Application.Features.ContentVersions.ListReviewDue;

public sealed record ReviewDueItem(Guid ContentId, string Slug, Guid VersionId, string Language, string Title, DateOnly ReviewDueAt);
