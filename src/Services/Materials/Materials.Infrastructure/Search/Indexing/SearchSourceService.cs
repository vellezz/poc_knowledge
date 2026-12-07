using Materials.Application.Features.Reading;
using Materials.Application.Features;
using Materials.Application.Features.Search;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.Courses;
using Materials.Domain.Markup;
using Materials.Infrastructure.Features.Reading;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Search.Indexing;

// What the index holds of a published content or course. Type is the content type; a course has none. ModuleTitles belong to a course only.
public sealed record IndexableSubject(
    SubjectKind Kind, Guid Id, Guid VersionId, LanguageCode Language, string Slug, ContentType? Type, string Title, string? Summary,
    IReadOnlyList<string> TagNames, IReadOnlyList<string> TagCodes, IReadOnlyList<string>? ModuleTitles, string BodyText,
    IReadOnlyList<ExperienceCode> Experiences, string? Level, string? AgeBand, DateTimeOffset PublishedAt);

public sealed class SearchSourceService(MaterialsDbContext db, IMarkupProcessor markup)
{
    public async Task<IndexableSubject?> GetPublishedAsync(Guid id, LanguageCode language, CancellationToken ct)
        => (await GetPublishedAsync([id], language, ct)).SingleOrDefault();

    // An identifier belongs to a content or to a course, so both are looked up.
    public async Task<IReadOnlyList<IndexableSubject>> GetPublishedAsync(IReadOnlyCollection<Guid> ids, LanguageCode language, CancellationToken ct)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var wanted = ids.Distinct().ToList();
        return [.. (await ContentsAsync(wanted, language, ct)).Concat(await CoursesAsync(wanted, language, ct)).OrderBy(s => s.Id)];
    }

    public async Task<IReadOnlyDictionary<Guid, Guid>> ListPublishedVersionsAsync(LanguageCode language, CancellationToken ct)
    {
        var contents = await db.IndexableContentVersions(language).Select(v => new { v.ContentId, v.Id }).ToListAsync(ct);
        var courses = await db.IndexableCourseVersions(language).Select(v => new { v.CourseId, v.Id }).ToListAsync(ct);
        return contents.Select(v => (Id: v.ContentId.Value, VersionId: v.Id.Value))
            .Concat(courses.Select(v => (Id: v.CourseId.Value, VersionId: v.Id.Value)))
            .ToDictionary(v => v.Id, v => v.VersionId);
    }

    public Task<bool> LanguageExistsAsync(LanguageCode code, CancellationToken ct)
        => db.Languages.AsNoTracking().AnyAsync(l => l.Code == code, ct);

    private async Task<List<IndexableSubject>> ContentsAsync(IReadOnlyCollection<Guid> ids, LanguageCode language, CancellationToken ct)
    {
        var wanted = ids.Select(ContentId.From).ToList();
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
        return [.. rows.Select(r => Subject(
            SubjectKind.Content, r.ContentId.Value, r.Id.Value, r.Language, r.Slug, r.Type, r.Title, r.Summary, null, r.Markdown,
            tags.GetValueOrDefault(r.Id.Value), r.TagCodes, r.Experiences, r.Level, r.AgeBand, r.PublishedAt))];
    }

    private async Task<List<IndexableSubject>> CoursesAsync(IReadOnlyCollection<Guid> ids, LanguageCode language, CancellationToken ct)
    {
        var wanted = ids.Select(CourseId.From).ToList();
        var rows = await (
                from v in db.IndexableCourseVersions(language)
                where wanted.Contains(v.CourseId)
                join c in db.Courses on v.CourseId equals c.Id
                select new
                {
                    v.Id, v.CourseId, v.Language, c.Slug, v.Title, v.Summary, v.Body.Markdown, v.Level, v.AgeBand,
                    PublishedAt = v.PublishedAt!.Value,
                    Experiences = v.Experiences.Select(e => e.Code).ToList(),
                    TagCodes = v.Tags.Select(t => t.Code).ToList(),
                    ModuleTitles = v.Modules.OrderBy(m => m.Order).Select(m => m.Title).ToList(),
                })
            .AsSplitQuery()
            .ToListAsync(ct);
        var tags = await ReaderTags.ForCourseVersionsAsync(db, [.. rows.Select(r => r.Id.Value)], language, ct);
        return [.. rows.Select(r => Subject(
            SubjectKind.Course, r.CourseId.Value, r.Id.Value, r.Language, r.Slug, null, r.Title, r.Summary, r.ModuleTitles, r.Markdown,
            tags.GetValueOrDefault(r.Id.Value), r.TagCodes, r.Experiences, r.Level, r.AgeBand, r.PublishedAt))];
    }

    // The plain text is not stored: it is computed from the markdown each time the document is built.
    private IndexableSubject Subject(
        SubjectKind kind, Guid id, Guid versionId, LanguageCode language, Slug slug, ContentType? type, string title, string? summary,
        IReadOnlyList<string>? moduleTitles, string markdown,
        IReadOnlyList<ReadingTagDto>? tags, IReadOnlyList<DictionaryCode> tagCodes, IReadOnlyList<ExperienceCode> experiences,
        string? level, string? ageBand, DateTimeOffset publishedAt)
        => new(
            kind, id, versionId, language, slug.Value, type, title, summary,
            [.. (tags ?? []).Select(t => t.Name)],
            [.. tagCodes.Select(t => t.Value).Order(StringComparer.Ordinal)],
            moduleTitles,
            markup.Process(markdown).BodyText,
            [.. experiences.OrderBy(e => e.Value, StringComparer.Ordinal)],
            level, ageBand, publishedAt);
}
