using Materials.Application.Features;
using Materials.Application.Features.Search.SyncEditorialSearch;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Search.Editorial;

// The versions are walked in the order of their changes, as the readers' synchronisation does. A version that is gone
// stays in the index: the list asks the database for the versions found, so what does not exist is never shown.
internal sealed class SyncEditorialSearchHandler(MaterialsDbContext db, EditorialIndex index)
    : IRequestHandler<SyncEditorialSearchCommand, Result<EditorialSearchSync>>
{
    public async Task<Result<EditorialSearchSync>> Handle(SyncEditorialSearchCommand request, CancellationToken ct)
    {
        // A change still being written has a lower mark than the ones already saved, so the walk stops before it.
        var upper = await db.Database.SqlQuery<long>($"SELECT CAST(MIN_ACTIVE_ROWVERSION() AS bigint) AS [Value]").SingleAsync(ct);
        var (contentsAfter, coursesAfter) = (request.ContentsAfter, request.CoursesAfter);
        var names = (await db.Tags.AsNoTracking().Select(t => new { t.Language, t.Code, t.Name }).ToListAsync(ct))
            .ToDictionary(t => (t.Language, t.Code), t => t.Name);
        string[] NamesOf(LanguageCode language, IEnumerable<DictionaryCode> codes)
            => [.. codes.Select(code => names.GetValueOrDefault((language, code))).OfType<string>()];

        var contents = await db.ContentVersions.IgnoreQueryFilters().AsNoTracking()
            .Where(v => v.RowVersion > contentsAfter && v.RowVersion < upper).OrderBy(v => v.RowVersion).Take(request.AtMost)
            .Select(v => new { v.Id, v.Language, v.Title, v.Summary, Body = v.Body.Markdown, v.RowVersion, Tags = v.Tags.Select(t => t.Code).ToList() })
            .ToListAsync(ct);
        var courses = await db.CourseVersions.IgnoreQueryFilters().AsNoTracking()
            .Where(v => v.RowVersion > coursesAfter && v.RowVersion < upper).OrderBy(v => v.RowVersion).Take(request.AtMost)
            .Select(v => new { v.Id, v.Language, v.Title, v.Summary, Body = v.Body.Markdown, v.RowVersion, Tags = v.Tags.Select(t => t.Code).ToList() })
            .ToListAsync(ct);

        await index.AddAsync(
        [
            .. contents.Select(v => new EditorialDocument
            {
                Id = v.Id.Value.ToString(), Kind = EnumText.ToText(SubjectKind.Content), Language = v.Language.Value,
                Title = v.Title, Summary = v.Summary, Body = v.Body, TagNames = NamesOf(v.Language, v.Tags),
            }),
            .. courses.Select(v => new EditorialDocument
            {
                Id = v.Id.Value.ToString(), Kind = EnumText.ToText(SubjectKind.Course), Language = v.Language.Value,
                Title = v.Title, Summary = v.Summary, Body = v.Body, TagNames = NamesOf(v.Language, v.Tags),
            }),
        ], ct);

        return new EditorialSearchSync(
            contents.Count == 0 ? contentsAfter : contents[^1].RowVersion, courses.Count == 0 ? coursesAfter : courses[^1].RowVersion,
            contents.Count + courses.Count);
    }
}
