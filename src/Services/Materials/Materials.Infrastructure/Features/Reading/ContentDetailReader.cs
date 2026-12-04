using System.Text.Json;
using Materials.Application.Features.Reading;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions;
using Materials.Domain.Markup;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

internal sealed class ContentDetailReader(MaterialsDbContext db, ContentSummaryReader summaries)
{
    public async Task<PublishedContentRow?> FindAsync(ReaderContext reader, string slug, CancellationToken ct)
    {
        if (!Slug.Create(slug).TryGetValue(out var wanted, out _)) return null;
        return await (from v in db.VisibleContentVersions(reader)
                join c in db.Contents on v.ContentId equals c.Id
                where c.Slug == wanted
                select new PublishedContentRow(
                    new SummaryProjection(v.ContentId.Value, c.Slug.Value, c.Type, v.Id.Value, v.Language, v.Title, v.Summary, v.DurationSec,
                        v.Level, v.AgeBand, v.PublishedAt!.Value, v.MinAppVersion, v.AllowOffline),
                    v.Body.SchemaVersion, v.Body.Json, v.Completion.Percent, v.Completion.MinSec, v.OfflineSizeBytes))
            .SingleOrDefaultAsync(ct);
    }

    public async Task<(ReadingContentDetail Detail, IReadOnlyList<Guid> PhotoMediaIds)> DetailAsync(PublishedContentRow row, LanguageCode language, CancellationToken ct)
    {
        var versionId = ContentVersionId.From(row.Summary.VersionId);
        var version = db.ContentVersions.AsNoTracking().Where(v => v.Id == versionId);
        var summary = (await summaries.SummariesAsync([row.Summary], language, ct)).Single();
        var persons = await (
                from p in version.SelectMany(v => v.People)
                join person in db.People.Where(x => x.Language == language) on p.Code equals person.Code
                orderby p.Order
                select new { Code = person.Code.Value, person.Name, person.Title, person.Bio, person.PhotoMediaId, p.Role })
            .ToListAsync(ct);
        var sources = await version.SelectMany(v => v.Sources)
            .OrderBy(s => s.Order)
            .Select(s => new SourceDto(s.Code, s.Text, s.Url, s.Doi))
            .ToListAsync(ct);
        var followUps = await version.SelectMany(v => v.FollowUps)
            .OrderBy(f => f.Order)
            .Select(f => new { f.Kind, f.ExternalId, f.Label, f.Role })
            .ToListAsync(ct);
        var termCodes = version.SelectMany(v => v.References)
            .Where(r => r.Kind == ReferenceKind.Term && r.Code != null)
            .Select(r => r.Code!);
        var terms = await db.Terms.AsNoTracking()
            .Where(t => t.Language == language && termCodes.Contains((string)t.Code))
            .OrderBy(t => t.Code)
            .Select(t => new ReadingTermDto(t.Code.Value, t.Name, t.Definition))
            .ToListAsync(ct);
        var requiredQuizIds = await version.SelectMany(v => v.References)
            .Where(r => r.Kind == ReferenceKind.Quiz && r.RequiredForCompletion && r.ExternalId != null)
            .Select(r => r.ExternalId!.Value)
            .Distinct()
            .ToListAsync(ct);
        var mediaIds = await version.SelectMany(v => v.Media)
            .Select(m => m.MediaId)
            .ToListAsync(ct);

        using var body = JsonDocument.Parse(row.BodyJson);
        var detail = new ReadingContentDetail(
            summary,
            row.BodySchemaVersion,
            body.RootElement.Clone(),
            [.. persons.Select(p => new ReadingPersonDto(p.Code, p.Name, p.Title, p.Bio,
                p.PhotoMediaId is { } photo ? ExternalId.Format(photo) : null, EnumText.ToText(p.Role)))],
            sources,
            [.. followUps.Select(f => new ReadingFollowUpDto(EnumText.ToText(f.Kind), ExternalId.Format(f.ExternalId), f.Label, EnumText.ToText(f.Role)))],
            terms,
            new CompletionDto(row.CompletionPercent, row.CompletionMinSec,
                [.. requiredQuizIds.Select(ExternalId.Format).Order(StringComparer.Ordinal)]),
            [.. mediaIds.Select(ExternalId.Format).Order(StringComparer.Ordinal)]);
        return (detail, [.. persons.Where(p => p.PhotoMediaId is not null).Select(p => p.PhotoMediaId!.Value)]);
    }
}
