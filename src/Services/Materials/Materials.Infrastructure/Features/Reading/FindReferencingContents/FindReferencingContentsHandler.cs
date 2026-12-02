using Materials.Application.Common;
using Materials.Application.Features.Reading;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using FindReferencingContentsQuery = Materials.Application.Features.Reading.FindReferencingContents.FindReferencingContents;

namespace Materials.Infrastructure.Features.Reading.FindReferencingContents;

internal sealed class FindReferencingContentsHandler(MaterialsDbContext db, ReaderDictionary dictionary, ContentSummaryReader summaries)
    : IRequestHandler<FindReferencingContentsQuery, Result<Page<ContentSummary>>>
{
    public async Task<Result<Page<ContentSummary>>> Handle(FindReferencingContentsQuery query, CancellationToken cancellationToken)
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
        var matches = target.Matches();
        var versions = db.VisibleContentVersions(reader)
            .Where(v => v.References.AsQueryable().Where(matches).Any(x => role == null || x.Role == role));
        return await summaries.PageAsync(versions, page, reader, cancellationToken);
    }
}
