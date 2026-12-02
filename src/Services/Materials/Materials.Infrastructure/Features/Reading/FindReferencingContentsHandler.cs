using Materials.Application.Common;
using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.FindReferencingContents;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read;
using MediatR;

namespace Materials.Infrastructure.Features.Reading;

/// <summary>
/// Zapytanie w drugą stronę dla czytelnika: opublikowane materiały widoczne dla niego, których opublikowana wersja wskazuje
/// kod (opcjonalnie z rolą), od najnowszych, stronicowane kursorem.
/// </summary>
internal sealed class FindReferencingContentsHandler(MaterialsReadDbContext db, ReaderDictionary dictionary, ContentSummaryReader summaries)
    : IRequestHandler<FindReferencingContents, Result<Page<ContentSummary>>>
{
    public async Task<Result<Page<ContentSummary>>> Handle(FindReferencingContents query, CancellationToken cancellationToken)
    {
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        if (!ReferenceTarget.Parse(query.Kind, query.Code, allowMedia: false).TryGetValue(out var target, out var invalidTarget)) return invalidTarget;
        ReferenceRole? role = null;
        if (query.Role is not null)
        {
            if (!EnumText.TryParse<ReferenceRole>(query.Role, out var parsedRole))
                return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametr role to checks albo suggests.");
            role = parsedRole;
        }

        if (!ReaderListing.Parse(null, query.Cursor, query.Limit).TryGetValue(out var page, out var invalidPage)) return invalidPage;
        var references = db.ContentVersionReferences.Where(target.Matches());
        if (role is { } r) references = references.Where(x => x.Role == r);
        var versions = db.VisibleContentVersions(reader).Where(v => references.Any(x => x.VersionId == v.Id));
        return await summaries.PageAsync(versions, page, reader, cancellationToken);
    }
}
