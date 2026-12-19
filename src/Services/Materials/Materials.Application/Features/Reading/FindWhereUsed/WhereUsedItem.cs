namespace Materials.Application.Features.Reading.FindWhereUsed;

// Kind tells whether the version belongs to a content (ContentId) or to a course (CourseId); a person (PersonCode) uses a file as its photo
// and has no version, state or placement; its title is the name.
public sealed record WhereUsedItem(
    string Kind, Guid? ContentId, Guid? CourseId, Guid? VersionId, string Language, string? State, string? Placement, string Title, string? PersonCode = null);
