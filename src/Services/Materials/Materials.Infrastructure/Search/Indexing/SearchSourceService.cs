using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.Markup;
using Materials.Infrastructure.Features.Reading;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Search.Indexing;

public sealed record IndexableContent(
    Guid ContentId, Guid VersionId, LanguageCode Language, string Slug, string Type, string Title, string? Summary,
    IReadOnlyList<string> TagNames, IReadOnlyList<string> TagCodes, string BodyText,
    IReadOnlyList<ExperienceCode> Experiences, string? Level, string? AgeBand, DateTimeOffset PublishedAt);

public sealed class SearchSourceService(MaterialsDbContext db, IMarkupProcessor markup)
{
    public async Task<IndexableContent?> GetPublishedAsync(Guid contentId, LanguageCode language, CancellationToken ct)
        => (await GetPublishedAsync([contentId], language, ct)).SingleOrDefault();

    public async Task<IReadOnlyList<IndexableContent>> GetPublishedAsync(IReadOnlyCollection<Guid> contentIds, LanguageCode language, CancellationToken ct)
    {
        if (contentIds.Count == 0)
        {
            return [];
        }

        var wanted = contentIds.Distinct().Select(ContentId.From).ToList();
        var rows = await (
                from v in db.IndexableContentVersions(language)
                where wanted.Contains(v.ContentId)
                join c in db.Contents on v.ContentId equals c.Id
                select new
                {
                    v.Id, v.ContentId, v.Language, c.Slug, c.Type, v.Title, v.Summary, v.Body.Markdown, v.Level, v.AgeBand,
                    PublishedAt = v.PublishedAt!.Value,
                    Experiences = v.Experiences.Select(e => e.Code).ToList(),
                    TagCodes = v.Tags.Select(t => t.Code).ToList(),
                })
            .AsSplitQuery()
            .ToListAsync(ct);
        var tags = await ReaderTags.ForContentVersionsAsync(db, [.. rows.Select(r => r.Id.Value)], language, ct);
        return [.. rows.OrderBy(r => r.ContentId.Value).Select(r => new IndexableContent(
            r.ContentId.Value, r.Id.Value, r.Language, r.Slug.Value, EnumText.ToText(r.Type), r.Title, r.Summary,
            [.. (tags.GetValueOrDefault(r.Id.Value) ?? []).Select(t => t.Name)],
            [.. r.TagCodes.Select(t => t.Value).Order(StringComparer.Ordinal)],
            markup.Process(r.Markdown).BodyText,
            [.. r.Experiences.OrderBy(e => e.Value, StringComparer.Ordinal)],
            r.Level, r.AgeBand, r.PublishedAt))];
    }

    public async Task<IReadOnlyDictionary<Guid, Guid>> ListPublishedVersionsAsync(LanguageCode language, CancellationToken ct)
        => await db.IndexableContentVersions(language)
            .Select(v => new { v.ContentId, v.Id })
            .ToDictionaryAsync(v => v.ContentId.Value, v => v.Id.Value, ct);

    public Task<bool> LanguageExistsAsync(LanguageCode code, CancellationToken ct)
        => db.Languages.AsNoTracking().AnyAsync(l => l.Code == code, ct);
}
