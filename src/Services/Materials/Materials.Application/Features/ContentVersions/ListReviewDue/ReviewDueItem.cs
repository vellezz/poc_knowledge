namespace Materials.Application.Features.ContentVersions.ListReviewDue;

// Kind tells whether the version belongs to a content (ContentId) or to a course (CourseId).
public sealed record ReviewDueItem(
    string Kind, Guid? ContentId, Guid? CourseId, string Slug, Guid VersionId, string Language, string Title, DateOnly ReviewDueAt);
