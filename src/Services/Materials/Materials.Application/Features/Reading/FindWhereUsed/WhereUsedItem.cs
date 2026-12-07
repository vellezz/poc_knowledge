namespace Materials.Application.Features.Reading.FindWhereUsed;

// Kind tells whether the version belongs to a content (ContentId) or to a course (CourseId).
public sealed record WhereUsedItem(
    string Kind, Guid? ContentId, Guid? CourseId, string Slug, Guid VersionId, string Language, string State, string Placement);
