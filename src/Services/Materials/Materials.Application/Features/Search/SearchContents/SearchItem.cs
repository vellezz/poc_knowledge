using Materials.Application.Features.Reading;

namespace Materials.Application.Features.Search.SearchContents;

// Kind tells which of the two summaries the hit carries.
public sealed record SearchItem(string Kind, ContentSummary? Content, CourseSummary? Course, string? Snippet);
