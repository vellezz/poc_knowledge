using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Infrastructure.Features.Reading;
using Materials.Infrastructure.Persistence.Read;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Search.Indexing;

/// <summary>
/// Stan opublikowany materiału w jednym języku, jaki trafia do wyszukiwania: dane obecnie opublikowanej wersji,
/// experience tej wersji, kody jej tagów i nazwy tagów w tym języku (tag bez nazwy w tym języku jest pomijany w nazwach).
/// </summary>
public sealed record IndexableContent(
    Guid ContentId, Guid VersionId, LanguageCode Language, string Slug, string Type, string Title, string? Summary,
    IReadOnlyList<string> TagNames, IReadOnlyList<string> TagCodes, string BodyText,
    IReadOnlyList<ExperienceCode> Experiences, string? Level, string? AgeBand, DateTimeOffset PublishedAt);

/// <summary>
/// Źródło danych wyszukiwania: obecny stan Katalogu (nie treść zdarzenia), więc indeksowanie jest uzgadnianiem stanu —
/// odporne na powtórzenia i kolejność zdarzeń. Materiał jest indeksowany w języku, gdy nie jest usunięty i ma w tym
/// języku wersję <c>published</c> (<see cref="Visibility.IndexableContentVersions"/>); experience nie zawęża, bo jest filtrem indeksu.
/// </summary>
public sealed class SearchSourceService(MaterialsReadDbContext db)
{
    /// <summary>Opublikowany stan materiału w języku albo <c>null</c>, gdy go nie ma (wycofany, usunięty, nieznany).</summary>
    public async Task<IndexableContent?> GetPublishedAsync(Guid contentId, LanguageCode language, CancellationToken ct)
        => (await GetPublishedAsync([contentId], language, ct)).SingleOrDefault();

    /// <summary>Opublikowane stany wskazanych materiałów w języku, uporządkowane po identyfikatorze; nieopublikowane pominięte.</summary>
    public async Task<IReadOnlyList<IndexableContent>> GetPublishedAsync(IReadOnlyCollection<Guid> contentIds, LanguageCode language, CancellationToken ct)
    {
        if (contentIds.Count == 0)
        {
            return [];
        }

        var wanted = contentIds.Distinct().ToList();
        var rows = await (
                from v in db.IndexableContentVersions(language)
                where wanted.Contains(v.ContentId)
                join c in db.Contents on v.ContentId equals c.Id
                select new
                {
                    v.Id, v.ContentId, v.Language, c.Slug, c.Type, v.Title, v.Summary, v.BodyText, v.Level, v.AgeBand,
                    PublishedAt = v.PublishedAt!.Value,
                    Experiences = db.ContentVersionExperiences.Where(e => e.VersionId == v.Id).Select(e => e.ExperienceCode).ToList(),
                    TagCodes = db.ContentVersionTags.Where(t => t.VersionId == v.Id).Select(t => t.TagCode).ToList(),
                })
            .AsSplitQuery()
            .ToListAsync(ct);

        var tags = await ReaderTags.ForContentVersionsAsync(db, [.. rows.Select(r => r.Id)], language, ct);
        return [.. rows.OrderBy(r => r.ContentId).Select(r => new IndexableContent(
            r.ContentId, r.Id, r.Language, r.Slug, EnumText.ToText(r.Type), r.Title, r.Summary,
            [.. (tags.GetValueOrDefault(r.Id) ?? []).Select(t => t.Name)],
            [.. r.TagCodes.Order(StringComparer.Ordinal)],
            r.BodyText,
            [.. r.Experiences.OrderBy(e => e.Value, StringComparer.Ordinal)],
            r.Level, r.AgeBand, r.PublishedAt))];
    }

    /// <summary>
    /// Materiały opublikowane teraz w języku: identyfikator materiału → identyfikator opublikowanej wersji (do przebudowy
    /// indeksu partiami i do wykrycia zmian, które zaszły w jej trakcie).
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, Guid>> ListPublishedVersionsAsync(LanguageCode language, CancellationToken ct)
        => await db.IndexableContentVersions(language)
            .Select(v => new { v.ContentId, v.Id })
            .ToDictionaryAsync(v => v.ContentId, v => v.Id, ct);

    /// <summary>Czy kod języka istnieje w słowniku języków.</summary>
    public Task<bool> LanguageExistsAsync(LanguageCode code, CancellationToken ct)
        => db.Languages.AsNoTracking().AnyAsync(l => l.Code == code, ct);
}
