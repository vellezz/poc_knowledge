using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Shared.Domain;
using Materials.Shared.Paging;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Application.Dictionaries;

/// <summary>
/// Słowniczek pojęć: wiersz na kod i język, usuwanie miękkie. Pojęcia, na które wskazuje opublikowana wersja
/// w tym języku, nie da się usunąć. <c>PUT</c> na usuniętym pojęciu przywraca ten sam wiersz.
/// </summary>
public sealed class TermService(CatalogDbContext db, TimeProvider clock)
{
    private const int NameMaxLength = 300;

    public async Task<Result<Upserted<TermDto>>> UpsertAsync(string code, string language, TermInput input, CancellationToken ct)
    {
        var errors = new List<ValidationError>();
        var languageCode = await DictionaryKeys.ValidateAsync(db, code, language, errors, ct);
        FieldRules.RequiredText(errors, "name", input.Name, NameMaxLength);
        FieldRules.RequiredText(errors, "definition", input.Definition);
        if (errors.Count > 0)
        {
            return Failure.Validation(errors);
        }

        // Indeks unikalny obejmuje też usunięte pojęcia, więc usunięte jest przywracane, a nie wstawiane obok.
        return await SqlErrors.UpsertWithRetryAsync(db, async () =>
        {
            var term = await db.Terms.IgnoreQueryFilters().SingleOrDefaultAsync(t => t.Code == code && t.Language == languageCode, ct);
            var created = term is null || term.IsDeleted;
            if (term is null)
            {
                term = new Term { Id = Guid.CreateVersion7(), Code = code, Language = languageCode! };
                db.Terms.Add(term);
            }

            term.Name = input.Name!;
            term.Definition = input.Definition!;
            term.IsDeleted = false;
            term.UpdatedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);
            return new Upserted<TermDto>(ToDto(term), created);
        });
    }

    public async Task<Result<TermDto>> GetAsync(string code, string language, CancellationToken ct)
        => await db.Terms.AsNoTracking().SingleOrDefaultAsync(t => t.Code == code && t.Language == language, ct) is { } term
            ? ToDto(term)
            : NotFound(code, language);

    public async Task<Result<Page<TermDto>>> ListAsync(string? language, string? cursor, int? limit, CancellationToken ct)
    {
        var paging = DictionaryKeys.Paging(cursor, limit);
        if (!paging.IsSuccess)
        {
            return paging.Failure!;
        }

        var (take, afterCode, afterId) = paging.Value;
        var query = db.Terms.AsNoTracking();
        if (language is not null)
        {
            query = query.Where(t => t.Language == language);
        }

        if (afterCode is not null)
        {
            query = query.Where(t => string.Compare(t.Code, afterCode) > 0 || (t.Code == afterCode && t.Id.CompareTo(afterId) > 0));
        }

        var rows = await query.OrderBy(t => t.Code).ThenBy(t => t.Id).Take(take + 1).ToListAsync(ct);
        return DictionaryKeys.ToPage(rows, take, t => t.Code, t => t.Id, ToDto);
    }

    public async Task<Result<Done>> DeleteAsync(string code, string language, CancellationToken ct)
    {
        var term = await db.Terms.SingleOrDefaultAsync(t => t.Code == code && t.Language == language, ct);
        if (term is null)
        {
            return NotFound(code, language);
        }

        var inUse = await db.ContentVersionReferences.AnyAsync(r =>
            r.Kind == ReferenceKind.Term && r.Code == term.Code
            && r.Version.Language == term.Language && r.Version.State == VersionState.Published && !r.Version.Content.IsDeleted, ct);
        if (inUse)
        {
            return Failure.Conflict(CatalogErrors.InUse, $"Pojęcie '{code}' ({language}) jest używane w opublikowanej wersji materiału.");
        }

        term.IsDeleted = true;
        term.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return Done.Value;
    }

    private static TermDto ToDto(Term t) => new(t.Code, t.Language, t.Name, t.Definition, t.UpdatedAt);

    private static Failure NotFound(string code, string language) => Failure.NotFound($"Pojęcie '{code}' ({language}) nie istnieje.");
}
