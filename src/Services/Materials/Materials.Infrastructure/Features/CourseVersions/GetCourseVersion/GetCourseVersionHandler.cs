using Materials.Application.Features.CourseVersions.GetCourseVersion;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.CourseVersions;
using Materials.Domain.Markup;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.CourseVersions.GetCourseVersion;

internal sealed class GetCourseVersionHandler(MaterialsDbContext db, IMarkupProcessor markup) : IRequestHandler<GetCourseVersionQuery, Result<CourseVersionDetail>>
{
    public async Task<Result<CourseVersionDetail>> Handle(GetCourseVersionQuery query, CancellationToken cancellationToken)
    {
        var versionId = CourseVersionId.From(query.VersionId);
        var version = await db.CourseVersions.AsNoTracking()
            .Include(v => v.Experiences).Include(v => v.Tags).Include(v => v.Media).Include(v => v.Modules).ThenInclude(m => m.Lessons)
            .AsSplitQuery()
            .SingleOrDefaultAsync(v => v.Id == versionId, cancellationToken);
        if (version is null) return Failure.NotFound($"Wersja {query.VersionId} nie istnieje.");

        var isStale = await StaleCheck.IsStaleAsync<CourseVersion, CourseVersionId>(
            db.CourseVersions.Where(v => v.CourseId == version.CourseId), version.SourceVersionId?.Value, cancellationToken);
        return VersionDetails.From(version, markup.Process(version.Body.Markdown), isStale, await LessonsAsync(version, cancellationToken));
    }

    // A withdrawn version may still point at a deleted content, so the filter of deleted ones is off.
    private async Task<IReadOnlyDictionary<ContentId, VersionDetails.LessonContent>> LessonsAsync(CourseVersion version, CancellationToken ct)
    {
        var ids = version.Modules.SelectMany(m => m.Lessons).Select(l => l.ContentId).Distinct().ToList();
        var types = await db.Contents.IgnoreQueryFilters().AsNoTracking().Where(c => ids.Contains(c.Id)).Select(c => new { c.Id, c.Type }).ToListAsync(ct);
        var versions = (await db.ContentVersions.IgnoreQueryFilters().AsNoTracking()
                .Where(v => ids.Contains(v.ContentId))
                .Select(v => new { v.ContentId, v.Language, v.VersionNo, v.State, v.Title })
                .ToListAsync(ct))
            .ToLookup(v => v.ContentId);
        return types.ToDictionary(c => c.Id, c => new VersionDetails.LessonContent(
            EnumText.ToText(c.Type),
            [.. versions[c.Id].OrderBy(v => v.Language.Value, StringComparer.Ordinal).ThenByDescending(v => v.VersionNo.Value)
                .Select(v => new LessonVersionDto(v.Language.Value, v.VersionNo.Value, EnumText.ToText(v.State), v.Title))]));
    }
}
