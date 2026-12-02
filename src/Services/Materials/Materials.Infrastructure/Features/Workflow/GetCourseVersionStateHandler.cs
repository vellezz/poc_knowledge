using Materials.Application.Features.Workflow;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Workflow;

internal sealed class GetCourseVersionStateHandler(MaterialsReadDbContext db) : IRequestHandler<GetCourseVersionState, Result<TransitionResult>>
{
    public async Task<Result<TransitionResult>> Handle(GetCourseVersionState query, CancellationToken cancellationToken)
    {
        var row = await db.CourseVersions.Where(v => v.Id == query.VersionId)
            .Select(v => new { v.State, v.PublishedAt, v.RowVersion }).SingleOrDefaultAsync(cancellationToken);
        if (row is null) return Failure.NotFound($"Wersja {query.VersionId} nie istnieje.");
        return new TransitionResult(query.VersionId, EnumText.ToText(row.State), row.PublishedAt, Convert.ToBase64String(row.RowVersion));
    }
}
