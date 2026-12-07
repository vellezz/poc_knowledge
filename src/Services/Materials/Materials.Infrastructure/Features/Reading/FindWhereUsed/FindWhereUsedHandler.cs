using Materials.Application.Features;
using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.FindWhereUsed;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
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
            select new { Version = v, c.Slug };
        var courseVersions =
            from v in db.CourseVersions.AsNoTracking()
            join c in db.Courses on v.CourseId equals c.Id
            select new { Version = v, c.Slug };

        List<Usage> usages;
        if (target.Kind is null)
        {
            var mediaId = target.ExternalId!.Value;
            var contents = await contentVersions
                .Where(x => x.Version.Media.Any(m => m.MediaId == mediaId))
                .Select(x => new { x.Version.ContentId, x.Slug, VersionId = x.Version.Id, x.Version.Language, x.Version.VersionNo, x.Version.State })
                .ToListAsync(cancellationToken);
            var courses = await courseVersions
                .Where(x => x.Version.Media.Any(m => m.MediaId == mediaId))
                .Select(x => new { x.Version.CourseId, x.Slug, VersionId = x.Version.Id, x.Version.Language, x.Version.VersionNo, x.Version.State })
                .ToListAsync(cancellationToken);
            usages =
            [
                .. contents.Select(r => new Usage(
                    SubjectKind.Content, r.ContentId.Value, r.Slug.Value, r.VersionId.Value, r.Language.Value, r.VersionNo.Value, r.State, ReferencePlacement.Body)),
                .. courses.Select(r => new Usage(
                    SubjectKind.Course, r.CourseId.Value, r.Slug.Value, r.VersionId.Value, r.Language.Value, r.VersionNo.Value, r.State, ReferencePlacement.Body)),
            ];
        }
        else
        {
            var matches = target.Matches();
            var contents = await contentVersions
                .SelectMany(x => x.Version.References.AsQueryable().Where(matches), (x, r) => new
                {
                    x.Version.ContentId, x.Slug, VersionId = x.Version.Id, x.Version.Language, x.Version.VersionNo, x.Version.State, r.Placement,
                })
                .Distinct()
                .ToListAsync(cancellationToken);
            var courseMatches = target.MatchesInCourse();
            var courses = await courseVersions
                .Where(x => x.Version.References.AsQueryable().Any(courseMatches))
                .Select(x => new { x.Version.CourseId, x.Slug, VersionId = x.Version.Id, x.Version.Language, x.Version.VersionNo, x.Version.State })
                .ToListAsync(cancellationToken);
            usages =
            [
                .. contents.Select(r => new Usage(
                    SubjectKind.Content, r.ContentId.Value, r.Slug.Value, r.VersionId.Value, r.Language.Value, r.VersionNo.Value, r.State, r.Placement)),
                .. courses.Select(r => new Usage(
                    SubjectKind.Course, r.CourseId.Value, r.Slug.Value, r.VersionId.Value, r.Language.Value, r.VersionNo.Value, r.State, ReferencePlacement.Body)),
            ];
        }

        return new ItemList<WhereUsedItem>([.. usages
            .OrderBy(u => u.Kind).ThenBy(u => u.Slug, StringComparer.Ordinal).ThenBy(u => u.Language, StringComparer.Ordinal).ThenBy(u => u.VersionNo).ThenBy(u => u.Placement)
            .Select(u => new WhereUsedItem(
                EnumText.ToText(u.Kind),
                u.Kind == SubjectKind.Content ? u.SubjectId : null,
                u.Kind == SubjectKind.Course ? u.SubjectId : null,
                u.Slug, u.VersionId, u.Language, EnumText.ToText(u.State), EnumText.ToText(u.Placement)))]);
    }

    private sealed record Usage(
        SubjectKind Kind, Guid SubjectId, string Slug, Guid VersionId, string Language, int VersionNo, VersionState State, ReferencePlacement Placement);
}
