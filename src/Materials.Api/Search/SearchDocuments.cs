using Materials.Catalog.Reading;
using Materials.Search;

namespace Materials.Api.Search;

/// <summary>Dokument wyszukiwania z opublikowanego stanu Katalogu (moduł wyszukiwania nie zna typów Katalogu).</summary>
internal static class SearchDocuments
{
    public static SearchDocument From(IndexableContent content) => new(
        content.ContentId, content.Language, content.Slug, content.Type, content.Title, content.Summary,
        content.TagNames, content.TagCodes, content.BodyText, content.Experiences, content.Level, content.AgeBand,
        content.PublishedAt.ToUnixTimeSeconds());
}
