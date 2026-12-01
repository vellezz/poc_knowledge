using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Shared.Domain;
using Materials.Shared.Paging;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Application.Dictionaries;

/// <summary>Tagi: wiersz na kod i język. Usunięcie twarde, zablokowane, gdy tag ma wersja nieusuniętego materiału.</summary>
public sealed class TagService(CatalogDbContext db)
{
    private const int NameMaxLength = 200;

    public async Task<Result<Upserted<TagDto>>> UpsertAsync(string code, string language, TagInput input, CancellationToken ct)
    {
        var errors = new List<ValidationError>();
        var languageCode = await DictionaryKeys.ValidateAsync(db, code, language, errors, ct);
        FieldRules.RequiredText(errors, "name", input.Name, NameMaxLength);
        if (errors.Count > 0)
        {
            return Failure.Validation(errors);
        }

        return await SqlErrors.UpsertWithRetryAsync(db, async () =>
        {
            var tag = await db.Tags.SingleOrDefaultAsync(t => t.Code == code && t.Language == languageCode, ct);
            var created = tag is null;
            if (tag is null)
            {
                tag = new Tag { Id = Guid.CreateVersion7(), Code = code, Language = languageCode! };
                db.Tags.Add(tag);
            }

            tag.Name = input.Name!;
            await db.SaveChangesAsync(ct);
            return new Upserted<TagDto>(ToDto(tag), created);
        });
    }

    public async Task<Result<TagDto>> GetAsync(string code, string language, CancellationToken ct)
        => await db.Tags.AsNoTracking().SingleOrDefaultAsync(t => t.Code == code && t.Language == language, ct) is { } tag
            ? ToDto(tag)
            : NotFound(code, language);

    public async Task<Result<Page<TagDto>>> ListAsync(string? language, string? cursor, int? limit, CancellationToken ct)
    {
        var paging = DictionaryKeys.Paging(cursor, limit);
        if (!paging.IsSuccess)
        {
            return paging.Failure!;
        }

        var (take, afterCode, afterId) = paging.Value;
        var query = db.Tags.AsNoTracking();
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
        var tag = await db.Tags.SingleOrDefaultAsync(t => t.Code == code && t.Language == language, ct);
        if (tag is null)
        {
            return NotFound(code, language);
        }

        var inUse = await db.ContentVersions.AnyAsync(v =>
            !v.Content.IsDeleted && v.Language == tag.Language && v.Tags.Any(t => t.TagCode == tag.Code), ct);
        if (inUse)
        {
            return Failure.Conflict(CatalogErrors.InUse, $"Tag '{code}' ({language}) jest przypisany do wersji materiału.");
        }

        db.Tags.Remove(tag);
        await db.SaveChangesAsync(ct);
        return Done.Value;
    }

    private static TagDto ToDto(Tag tag) => new(tag.Code, tag.Language, tag.Name);

    private static Failure NotFound(string code, string language) => Failure.NotFound($"Tag '{code}' ({language}) nie istnieje.");
}
