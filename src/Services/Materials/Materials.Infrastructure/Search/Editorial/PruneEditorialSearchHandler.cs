using Materials.Application.Features;
using Materials.Application.Features.Search.PruneEditorialSearch;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions;
using Materials.Domain.CourseVersions;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Search.Editorial;

// A version removed for good leaves its entry in the index, where it would take a place among the hits of one text.
// The whole index is read first and cleaned afterwards, so that removing does not shift the pages still to be read.
internal sealed class PruneEditorialSearchHandler(MaterialsDbContext db, EditorialIndex index)
    : IRequestHandler<PruneEditorialSearchCommand, Result<int>>
{
    private const int Page = 1000;

    public async Task<Result<int>> Handle(PruneEditorialSearchCommand request, CancellationToken ct)
    {
        var course = EnumText.ToText(SubjectKind.Course);
        List<string> gone = [];
        for (var offset = 0; ; offset += Page)
        {
            var held = await index.ListAsync(offset, Page, ct);
            var ids = held.Select(h => (h.Id, Parsed: Guid.TryParse(h.Id, out var id) ? id : (Guid?)null, IsCourse: h.Kind == course)).ToList();
            gone.AddRange(ids.Where(h => h.Parsed is null).Select(h => h.Id));
            var contents = ids.Where(h => h.Parsed is not null && !h.IsCourse).Select(h => ContentVersionId.From(h.Parsed!.Value)).ToList();
            var courses = ids.Where(h => h.Parsed is not null && h.IsCourse).Select(h => CourseVersionId.From(h.Parsed!.Value)).ToList();
            var liveContents = await db.ContentVersions.IgnoreQueryFilters().Where(v => contents.Contains(v.Id)).Select(v => v.Id).ToListAsync(ct);
            var liveCourses = await db.CourseVersions.IgnoreQueryFilters().Where(v => courses.Contains(v.Id)).Select(v => v.Id).ToListAsync(ct);
            gone.AddRange(contents.Except(liveContents).Select(id => id.Value.ToString()));
            gone.AddRange(courses.Except(liveCourses).Select(id => id.Value.ToString()));
            if (held.Count < Page) break;
        }

        await index.RemoveAsync(gone, ct);
        return gone.Count;
    }
}
