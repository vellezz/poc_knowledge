using Materials.Application.Common;
using Materials.Application.Features;
using Materials.Application.Features.Reading.FindUsedMedia;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.Markup;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading.FindUsedMedia;

internal sealed class FindUsedMediaHandler(MaterialsDbContext db) : IRequestHandler<FindUsedMediaQuery, Result<ItemList<string>>>
{
    private const int MaxCodes = 100;

    public async Task<Result<ItemList<string>>> Handle(FindUsedMediaQuery query, CancellationToken cancellationToken)
    {
        var codes = query.Codes ?? [];
        if (codes.Count > MaxCodes) return Failure.BadRequest(CatalogErrors.InvalidParameter, $"Parametr codes może mieć najwyżej {MaxCodes} wartości.");
        var ids = new List<Guid>();
        foreach (var code in codes)
        {
            if (!ExternalId.TryParse(code, out var id)) return Failure.BadRequest(CatalogErrorCodes.InvalidCode, $"Kod '{code}' nie jest identyfikatorem base62.");
            ids.Add(id);
        }

        var versions = db.ContentVersions.Where(v => v.State != VersionState.Withdrawn && db.Contents.Any(c => c.Id == v.ContentId));
        if (query.ContentId is { } only) versions = versions.Where(v => v.ContentId == ContentId.From(only));
        var inContents = versions.SelectMany(v => v.Media.Select(m => m.MediaId));
        var inCourses = db.CourseVersions.Where(v => v.State != VersionState.Withdrawn && db.Courses.Any(c => c.Id == v.CourseId))
            .SelectMany(v => v.Media.Select(m => m.MediaId));
        var onPhotos = db.People.Where(p => p.PhotoMediaId != null).Select(p => p.PhotoMediaId!.Value);
        var all = query.ContentId is null ? inContents.Union(inCourses).Union(onPhotos) : inContents.Distinct();
        var used = await (ids.Count == 0 ? all : all.Where(id => ids.Contains(id))).ToListAsync(cancellationToken);
        return new ItemList<string>([.. used.Select(ExternalId.Format).Order(StringComparer.Ordinal)]);
    }
}
