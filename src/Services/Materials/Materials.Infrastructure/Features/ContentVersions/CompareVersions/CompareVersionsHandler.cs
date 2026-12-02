using Materials.Application.Common;
using Materials.Application.Features.ContentVersions.CompareVersions;
using Materials.Domain.BuildingBlocks;
using MediatR;
using CompareVersionsQuery = Materials.Application.Features.ContentVersions.CompareVersions.CompareVersions;

namespace Materials.Infrastructure.Features.ContentVersions.CompareVersions;

internal sealed class CompareVersionsHandler(ContentVersionReader versions) : IRequestHandler<CompareVersionsQuery, Result<VersionComparison>>
{
    public async Task<Result<VersionComparison>> Handle(CompareVersionsQuery query, CancellationToken cancellationToken)
    {
        if (query.Left is not { } leftId || query.Right is not { } rightId)
            return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametry left i right (identyfikatory wersji) są wymagane.");
        if (await versions.FindAsync(leftId, cancellationToken) is not { } left) return Failure.NotFound($"Wersja {leftId} nie istnieje.");
        if (await versions.FindAsync(rightId, cancellationToken) is not { } right) return Failure.NotFound($"Wersja {rightId} nie istnieje.");
        if (left.ContentId != right.ContentId)
            return Failure.BadRequest(CatalogErrors.DifferentContent, "Porównywane wersje muszą należeć do tego samego materiału.");
        return new VersionComparison(left, right);
    }
}
