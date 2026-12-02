using Materials.Application.Common;
using Materials.Application.Features.Reading.GetOfflinePackage;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Markup;
using MediatR;
using GetOfflinePackageQuery = Materials.Application.Features.Reading.GetOfflinePackage.GetOfflinePackage;

namespace Materials.Infrastructure.Features.Reading.GetOfflinePackage;

internal sealed class GetOfflinePackageHandler(ReaderDictionary dictionary, ContentDetailReader details)
    : IRequestHandler<GetOfflinePackageQuery, Result<OfflinePackage>>
{
    public async Task<Result<OfflinePackage>> Handle(GetOfflinePackageQuery query, CancellationToken cancellationToken)
    {
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        if (await details.FindAsync(reader, query.Slug, cancellationToken) is not { } row) return Failure.NotFound($"Materiał '{query.Slug}' nie istnieje.");
        if (!row.Summary.AllowOffline) return Failure.Conflict(CatalogErrors.OfflineNotAllowed, "Ten materiał nie jest dostępny do pobrania offline.");
        var (detail, photoMediaIds) = await details.DetailAsync(row, reader.Language, cancellationToken);
        var media = detail.MediaCodes.Concat(photoMediaIds.Select(ExternalId.Format)).Distinct(StringComparer.Ordinal).ToList();
        return new OfflinePackage(detail, media, row.OfflineSizeBytes ?? 0);
    }
}
