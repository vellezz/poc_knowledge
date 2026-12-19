using Materials.Application.Common;
using Materials.Application.Features;
using Materials.Application.Features.Reading.FindUsedMedia;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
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

        var inContents = db.ContentVersions.Where(v => v.State != VersionState.Withdrawn && db.Contents.Any(c => c.Id == v.ContentId))
            .SelectMany(v => v.Media.Select(m => m.MediaId));
        var inCourses = db.CourseVersions.Where(v => v.State != VersionState.Withdrawn && db.Courses.Any(c => c.Id == v.CourseId))
            .SelectMany(v => v.Media.Select(m => m.MediaId));
        var onPhotos = db.People.Where(p => p.PhotoMediaId != null).Select(p => p.PhotoMediaId!.Value);
        var used = await inContents.Where(id => ids.Contains(id))
            .Union(inCourses.Where(id => ids.Contains(id)))
            .Union(onPhotos.Where(id => ids.Contains(id)))
            .ToListAsync(cancellationToken);
        return new ItemList<string>([.. used.Select(ExternalId.Format).Order(StringComparer.Ordinal)]);
    }
}
