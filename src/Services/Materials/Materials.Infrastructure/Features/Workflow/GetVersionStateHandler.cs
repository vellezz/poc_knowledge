using Materials.Application.Features.Workflow;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Workflow;

internal sealed class GetVersionStateHandler(MaterialsReadDbContext db) : IRequestHandler<GetVersionState, Result<TransitionResult>>
{
    public async Task<Result<TransitionResult>> Handle(GetVersionState query, CancellationToken cancellationToken)
    {
        var row = await db.ContentVersions.Where(v => v.Id == query.VersionId)
            .Select(v => new { v.State, v.PublishedAt, v.RowVersion }).SingleOrDefaultAsync(cancellationToken);
        if (row is null) return Failure.NotFound($"Wersja {query.VersionId} nie istnieje.");
        return new TransitionResult(query.VersionId, EnumText.ToText(row.State), row.PublishedAt, Convert.ToBase64String(row.RowVersion));
    }
}
