using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Markup;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Shared.Domain;
using Materials.Shared.Paging;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Application.Dictionaries;

/// <summary>
/// Osoby (podpis autora i recenzenta): wiersz na kod i język. Zdjęcie to identyfikator z rejestru mediów (base62 w API).
/// Usunięcie twarde, zablokowane, gdy osobę ma wersja nieusuniętego materiału.
/// </summary>
public sealed class PersonService(CatalogDbContext db)
{
    private const int NameMaxLength = 200;
    private const int TitleMaxLength = 200;

    public async Task<Result<Upserted<PersonDto>>> UpsertAsync(string code, string language, PersonInput input, CancellationToken ct)
    {
        var errors = new List<ValidationError>();
        var languageCode = await DictionaryKeys.ValidateAsync(db, code, language, errors, ct);
        FieldRules.RequiredText(errors, "name", input.Name, NameMaxLength);
        FieldRules.MaxLength(errors, "title", input.Title, TitleMaxLength);
        Guid? photo = null;
        if (input.PhotoMediaCode is not null && FieldRules.ExternalCode(errors, "photoMediaCode", input.PhotoMediaCode, out var photoId))
        {
            photo = photoId;
        }

        if (errors.Count > 0)
        {
            return Failure.Validation(errors);
        }

        return await SqlErrors.UpsertWithRetryAsync(db, async () =>
        {
            var person = await db.People.SingleOrDefaultAsync(p => p.Code == code && p.Language == languageCode, ct);
            var created = person is null;
            if (person is null)
            {
                person = new Person { Id = Guid.CreateVersion7(), Code = code, Language = languageCode! };
                db.People.Add(person);
            }

            person.Name = input.Name!;
            person.Title = input.Title;
            person.Bio = input.Bio;
            person.PhotoMediaId = photo;
            await db.SaveChangesAsync(ct);
            return new Upserted<PersonDto>(ToDto(person), created);
        });
    }

    public async Task<Result<PersonDto>> GetAsync(string code, string language, CancellationToken ct)
        => await db.People.AsNoTracking().SingleOrDefaultAsync(p => p.Code == code && p.Language == language, ct) is { } person
            ? ToDto(person)
            : NotFound(code, language);

    public async Task<Result<Page<PersonDto>>> ListAsync(string? language, string? cursor, int? limit, CancellationToken ct)
    {
        var paging = DictionaryKeys.Paging(cursor, limit);
        if (!paging.IsSuccess)
        {
            return paging.Failure!;
        }

        var (take, afterCode, afterId) = paging.Value;
        var query = db.People.AsNoTracking();
        if (language is not null)
        {
            query = query.Where(p => p.Language == language);
        }

        if (afterCode is not null)
        {
            query = query.Where(p => string.Compare(p.Code, afterCode) > 0 || (p.Code == afterCode && p.Id.CompareTo(afterId) > 0));
        }

        var rows = await query.OrderBy(p => p.Code).ThenBy(p => p.Id).Take(take + 1).ToListAsync(ct);
        return DictionaryKeys.ToPage(rows, take, p => p.Code, p => p.Id, ToDto);
    }

    public async Task<Result<Done>> DeleteAsync(string code, string language, CancellationToken ct)
    {
        var person = await db.People.SingleOrDefaultAsync(p => p.Code == code && p.Language == language, ct);
        if (person is null)
        {
            return NotFound(code, language);
        }

        var inUse = await db.ContentVersions.AnyAsync(v =>
            !v.Content.IsDeleted && v.Language == person.Language && v.People.Any(p => p.PersonCode == person.Code), ct);
        if (inUse)
        {
            return Failure.Conflict(CatalogErrors.InUse, $"Osoba '{code}' ({language}) jest przypisana do wersji materiału.");
        }

        db.People.Remove(person);
        await db.SaveChangesAsync(ct);
        return Done.Value;
    }

    private static PersonDto ToDto(Person p)
        => new(p.Code, p.Language, p.Name, p.Title, p.Bio, p.PhotoMediaId is { } id ? ExternalId.Format(id) : null);

    private static Failure NotFound(string code, string language) => Failure.NotFound($"Osoba '{code}' ({language}) nie istnieje.");
}
