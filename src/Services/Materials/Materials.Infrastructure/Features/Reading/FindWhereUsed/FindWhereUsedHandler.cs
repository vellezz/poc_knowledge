using Materials.Application.Features;
using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.FindWhereUsed;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading.FindWhereUsed;

internal sealed class FindWhereUsedHandler(MaterialsDbContext db) : IRequestHandler<FindWhereUsedQuery, Result<ItemList<WhereUsedItem>>>
{
    public async Task<Result<ItemList<WhereUsedItem>>> Handle(FindWhereUsedQuery query, CancellationToken cancellationToken)
    {
        if (!ReferenceTarget.Parse(query.Kind, query.Code, allowMedia: true).TryGetValue(out var target, out var invalidTarget)) return invalidTarget;
        var contentVersions =
            from v in db.ContentVersions.AsNoTracking()
            join c in db.Contents on v.ContentId equals c.Id
            select v;
        var courseVersions =
            from v in db.CourseVersions.AsNoTracking()
            join c in db.Courses on v.CourseId equals c.Id
            select v;

        List<Usage> usages;
        List<WhereUsedItem> persons = [];
        if (target.Kind is null)
        {
            // A file can be deleted once only versions no reader gets any more use it: withdrawn ones (replaced ones are withdrawn too).
            var mediaId = target.ExternalId!.Value;
            var contents = await contentVersions
                .Where(x => x.State != VersionState.Withdrawn && x.Media.Any(m => m.MediaId == mediaId))
                .Select(x => new { x.ContentId, VersionId = x.Id, x.Language, x.VersionNo, x.State, x.Title })
                .ToListAsync(cancellationToken);
            var courses = await courseVersions
                .Where(x => x.State != VersionState.Withdrawn && x.Media.Any(m => m.MediaId == mediaId))
                .Select(x => new { x.CourseId, VersionId = x.Id, x.Language, x.VersionNo, x.State, x.Title })
                .ToListAsync(cancellationToken);
            usages =
            [
                .. contents.Select(r => new Usage(
                    SubjectKind.Content, r.ContentId.Value, r.VersionId.Value, r.Language.Value, r.VersionNo.Value, r.State, BodyPlacement, r.Title)),
                .. courses.Select(r => new Usage(
                    SubjectKind.Course, r.CourseId.Value, r.VersionId.Value, r.Language.Value, r.VersionNo.Value, r.State, BodyPlacement, r.Title)),
            ];
            persons = [.. (await db.People.AsNoTracking()
                    .Where(p => p.PhotoMediaId == mediaId)
                    .Select(p => new { p.Code, p.Language, p.Name })
                    .ToListAsync(cancellationToken))
                .OrderBy(p => p.Code.Value, StringComparer.Ordinal).ThenBy(p => p.Language.Value, StringComparer.Ordinal)
                .Select(p => new WhereUsedItem(PersonKind, null, null, null, p.Language.Value, null, null, p.Name, p.Code.Value))];
        }
        else
        {
            var matches = target.Matches();
            var contents = await contentVersions
                .SelectMany(x => x.References.AsQueryable().Where(matches), (x, r) => new
                {
                    x.ContentId, VersionId = x.Id, x.Language, x.VersionNo, x.State, x.Title, r.Placement,
                })
                .Distinct()
                .ToListAsync(cancellationToken);
            var courseMatches = target.MatchesInCourse();
            var courses = await courseVersions
                .Where(x => x.References.AsQueryable().Any(courseMatches))
                .Select(x => new { x.CourseId, VersionId = x.Id, x.Language, x.VersionNo, x.State, x.Title })
                .ToListAsync(cancellationToken);
            usages =
            [
                .. contents.Select(r => new Usage(
                    SubjectKind.Content, r.ContentId.Value, r.VersionId.Value, r.Language.Value, r.VersionNo.Value, r.State, EnumText.ToText(r.Placement), r.Title)),
                .. courses.Select(r => new Usage(
                    SubjectKind.Course, r.CourseId.Value, r.VersionId.Value, r.Language.Value, r.VersionNo.Value, r.State, BodyPlacement, r.Title)),
            ];
            if (target.Kind is ReferenceKind.Content)
            {
                var contentId = ContentId.From(target.ExternalId!.Value);
                var lessons = await courseVersions
                    .Where(x => x.Modules.Any(m => m.Lessons.Any(l => l.ContentId == contentId)))
                    .Select(x => new { x.CourseId, VersionId = x.Id, x.Language, x.VersionNo, x.State, x.Title })
                    .ToListAsync(cancellationToken);
                usages.AddRange(lessons.Select(r => new Usage(
                    SubjectKind.Course, r.CourseId.Value, r.VersionId.Value, r.Language.Value, r.VersionNo.Value, r.State, LessonPlacement, r.Title)));
            }
        }

        return new ItemList<WhereUsedItem>([.. usages
            .OrderBy(u => u.Kind).ThenBy(u => u.SubjectId).ThenBy(u => u.Language, StringComparer.Ordinal).ThenBy(u => u.VersionNo).ThenBy(u => u.Placement, StringComparer.Ordinal)
            .Select(u => new WhereUsedItem(
                EnumText.ToText(u.Kind),
                u.Kind == SubjectKind.Content ? u.SubjectId : null,
                u.Kind == SubjectKind.Course ? u.SubjectId : null,
                u.VersionId, u.Language, EnumText.ToText(u.State), u.Placement, u.Title)), .. persons]);
    }

    private const string PersonKind = "person";

    private const string LessonPlacement = "lesson";

    private static readonly string BodyPlacement = EnumText.ToText(ReferencePlacement.Body);

    private sealed record Usage(
        SubjectKind Kind, Guid SubjectId, Guid VersionId, string Language, int VersionNo, VersionState State, string Placement, string Title);
}
