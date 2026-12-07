using Materials.Domain.Common;
using Materials.Infrastructure.Search;

namespace Materials.Infrastructure.Search.Indexing;

internal static class SearchDocuments
{
    public static SearchDocument From(IndexableSubject subject) => new(
        subject.Id, subject.Kind, subject.Language, subject.Slug, subject.Type is { } type ? EnumText.ToText(type) : null, subject.Title, subject.Summary,
        subject.TagNames, subject.TagCodes, subject.ModuleTitles, subject.BodyText, subject.Experiences, subject.Level, subject.AgeBand,
        subject.PublishedAt.ToUnixTimeSeconds());
}
