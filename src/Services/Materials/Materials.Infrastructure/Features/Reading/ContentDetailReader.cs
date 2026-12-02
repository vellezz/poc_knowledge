using System.Text.Json;
using Materials.Application.Features.Reading;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Markup;
using Materials.Infrastructure.Persistence.Read;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

/// <summary>
/// Szczegóły opublikowanej wersji widocznego materiału — projekcja wspólna dla szczegółów i paczki offline. Niewidoczny
/// materiał to <c>null</c> (404 w handlerze).
/// </summary>
internal sealed class ContentDetailReader(MaterialsReadDbContext db, ContentSummaryReader summaries)
{
    /// <summary>Wiersz widocznej wersji materiału o slugu albo <c>null</c>.</summary>
    public Task<PublishedContentRow?> FindAsync(ReaderContext reader, string slug, CancellationToken ct)
        => (from v in db.VisibleContentVersions(reader)
            join c in db.Contents on v.ContentId equals c.Id
            where c.Slug == slug
            select new PublishedContentRow(
                new SummaryProjection(v.ContentId, c.Slug, c.Type, v.Id, v.Language, v.Title, v.Summary, v.DurationSec,
                    v.Level, v.AgeBand, v.PublishedAt!.Value, v.MinAppVersion, v.AllowOffline),
                v.BodySchemaVersion, v.BodyJson, v.CompletionPercent, v.CompletionMinSec, v.OfflineSizeBytes))
            .SingleOrDefaultAsync(ct);

    /// <summary>Szczegóły opublikowanej wersji; zwraca też zdjęcia osób z podpisu (do paczki offline).</summary>
    public async Task<(ContentDetail Detail, IReadOnlyList<Guid> PhotoMediaIds)> DetailAsync(PublishedContentRow row, LanguageCode language, CancellationToken ct)
    {
        var versionId = row.Summary.VersionId;
        var summary = (await summaries.SummariesAsync([row.Summary], language, ct)).Single();

        var persons = await (
                from p in db.ContentVersionPeople.AsNoTracking()
                where p.VersionId == versionId
                join person in db.People.AsNoTracking().Where(x => x.Language == language) on p.PersonCode equals person.Code
                orderby p.Order
                select new { person.Code, person.Name, person.Title, person.Bio, person.PhotoMediaId, p.Role })
            .ToListAsync(ct);

        var sources = await db.ContentVersionSources.AsNoTracking()
            .Where(s => s.VersionId == versionId).OrderBy(s => s.Order)
            .Select(s => new SourceDto(s.Code, s.Text, s.Url, s.Doi))
            .ToListAsync(ct);

        var followUps = await db.ContentVersionFollowUps.AsNoTracking()
            .Where(f => f.VersionId == versionId).OrderBy(f => f.Order)
            .Select(f => new { f.Kind, f.ExternalId, f.Label, f.Role })
            .ToListAsync(ct);

        var termCodes = db.ContentVersionReferences
            .Where(r => r.VersionId == versionId && r.Kind == ReferenceKind.Term && r.Code != null)
            .Select(r => r.Code!);
        var terms = await db.Terms.AsNoTracking()
            .Where(t => t.Language == language && termCodes.Contains(t.Code))
            .OrderBy(t => t.Code)
            .Select(t => new TermDto(t.Code, t.Name, t.Definition))
            .ToListAsync(ct);

        var requiredQuizIds = await db.ContentVersionReferences.AsNoTracking()
            .Where(r => r.VersionId == versionId && r.Kind == ReferenceKind.Quiz && r.RequiredForCompletion && r.ExternalId != null)
            .Select(r => r.ExternalId!.Value)
            .Distinct()
            .ToListAsync(ct);

        var mediaIds = await db.ContentVersionMedia.AsNoTracking()
            .Where(m => m.VersionId == versionId)
            .Select(m => m.MediaId)
            .ToListAsync(ct);

        using var body = JsonDocument.Parse(row.BodyJson);
        var detail = new ContentDetail(
            summary,
            row.BodySchemaVersion,
            body.RootElement.Clone(),
            [.. persons.Select(p => new PersonDto(p.Code, p.Name, p.Title, p.Bio,
                p.PhotoMediaId is { } photo ? ExternalId.Format(photo) : null, EnumText.ToText(p.Role)))],
            sources,
            [.. followUps.Select(f => new FollowUpDto(EnumText.ToText(f.Kind), ExternalId.Format(f.ExternalId), f.Label, EnumText.ToText(f.Role)))],
            terms,
            new CompletionDto(row.CompletionPercent, row.CompletionMinSec,
                [.. requiredQuizIds.Select(ExternalId.Format).Order(StringComparer.Ordinal)]),
            [.. mediaIds.Select(ExternalId.Format).Order(StringComparer.Ordinal)]);
        return (detail, [.. persons.Where(p => p.PhotoMediaId is not null).Select(p => p.PhotoMediaId!.Value)]);
    }
}
