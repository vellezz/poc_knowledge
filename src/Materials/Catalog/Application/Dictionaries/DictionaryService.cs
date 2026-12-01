using System.Text.RegularExpressions;
using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Shared.Domain;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Application.Dictionaries;

/// <summary>
/// Słowniki experience i języków (D8): nowy wpis bez migracji. Usunięcie twarde, zablokowane, gdy kodu używa
/// jakakolwiek wersja (a dla języka także tagi, osoby i nieusunięte pojęcia w tym języku).
/// </summary>
public sealed partial class DictionaryService(CatalogDbContext db)
{
    private const int NameMaxLength = 200;
    private const int LanguageNameMaxLength = 100;
    private const int CollationMaxLength = 128;

    [GeneratedRegex("^[A-Za-z0-9_]+$")]
    private static partial Regex CollationPattern();

    // --- experience ---

    public async Task<Result<Upserted<ExperienceDto>>> UpsertExperienceAsync(string code, ExperienceInput input, CancellationToken ct)
    {
        var errors = new List<ValidationError>();
        FieldRules.Code(errors, "code", code);
        FieldRules.RequiredText(errors, "name", input.Name, NameMaxLength);
        if (errors.Count > 0)
        {
            return Failure.Validation(errors);
        }

        return await SqlErrors.UpsertWithRetryAsync(db, async () =>
        {
            var experience = await db.Experiences.SingleOrDefaultAsync(e => e.Code == code, ct);
            var created = experience is null;
            if (experience is null)
            {
                experience = new Experience { Id = Guid.CreateVersion7(), Code = code };
                db.Experiences.Add(experience);
            }

            experience.Name = input.Name!;
            await db.SaveChangesAsync(ct);
            return new Upserted<ExperienceDto>(new ExperienceDto(experience.Code, experience.Name), created);
        });
    }

    public async Task<Result<ItemList<ExperienceDto>>> ListExperiencesAsync(CancellationToken ct)
        => new ItemList<ExperienceDto>(await db.Experiences.AsNoTracking().OrderBy(e => e.Code)
            .Select(e => new ExperienceDto(e.Code, e.Name)).ToListAsync(ct));

    public async Task<Result<Done>> DeleteExperienceAsync(string code, CancellationToken ct)
    {
        var experience = await db.Experiences.SingleOrDefaultAsync(e => e.Code == code, ct);
        if (experience is null)
        {
            return Failure.NotFound($"Experience '{code}' nie istnieje.");
        }

        var inUse = await db.ContentVersionExperiences.AnyAsync(e => e.ExperienceCode == experience.Code, ct)
                    || await db.CourseVersionExperiences.AnyAsync(e => e.ExperienceCode == experience.Code, ct);
        if (inUse)
        {
            return Failure.Conflict(CatalogErrors.InUse, $"Experience '{code}' jest używane przez wersje materiałów lub kursów.");
        }

        db.Experiences.Remove(experience);
        await db.SaveChangesAsync(ct);
        return Done.Value;
    }

    // --- języki ---

    public async Task<Result<Upserted<LanguageDto>>> UpsertLanguageAsync(string code, LanguageInput input, CancellationToken ct)
    {
        var errors = new List<ValidationError>();
        FieldRules.Code(errors, "code", code, FieldRules.LanguageMaxLength);
        FieldRules.RequiredText(errors, "name", input.Name, LanguageNameMaxLength);
        if (string.IsNullOrEmpty(input.Collation) || input.Collation.Length > CollationMaxLength || !CollationPattern().IsMatch(input.Collation))
        {
            errors.Add(ValidationError.ForField("collation", CatalogErrors.InvalidValue, "Kolacja musi pasować do ^[A-Za-z0-9_]+$."));
        }
        else if (!await CollationExistsAsync(input.Collation, ct))
        {
            errors.Add(ValidationError.ForField("collation", CatalogErrors.UnknownCollation, $"SQL Server nie zna kolacji '{input.Collation}'."));
        }

        if (errors.Count > 0)
        {
            return Failure.Validation(errors);
        }

        return await SqlErrors.UpsertWithRetryAsync(db, async () =>
        {
            var language = await db.Languages.SingleOrDefaultAsync(l => l.Code == code, ct);
            var created = language is null;
            if (language is null)
            {
                language = new Language { Id = Guid.CreateVersion7(), Code = code };
                db.Languages.Add(language);
            }

            language.Name = input.Name!;
            language.Collation = input.Collation!;
            await db.SaveChangesAsync(ct);
            return new Upserted<LanguageDto>(ToDto(language), created);
        });
    }

    public async Task<Result<ItemList<LanguageDto>>> ListLanguagesAsync(CancellationToken ct)
        => new ItemList<LanguageDto>(await db.Languages.AsNoTracking().OrderBy(l => l.Code)
            .Select(l => new LanguageDto(l.Code, l.Name, l.Collation)).ToListAsync(ct));

    public async Task<Result<Done>> DeleteLanguageAsync(string code, CancellationToken ct)
    {
        var language = await db.Languages.SingleOrDefaultAsync(l => l.Code == code, ct);
        if (language is null)
        {
            return Failure.NotFound($"Język '{code}' nie istnieje.");
        }

        var lang = language.Code;
        var inUse = await db.ContentVersions.AnyAsync(v => v.Language == lang, ct)
                    || await db.CourseVersions.AnyAsync(v => v.Language == lang, ct)
                    || await db.Tags.AnyAsync(t => t.Language == lang, ct)
                    || await db.People.AnyAsync(p => p.Language == lang, ct)
                    || await db.Terms.AnyAsync(t => t.Language == lang, ct);
        if (inUse)
        {
            return Failure.Conflict(CatalogErrors.InUse, $"Język '{code}' jest używany przez wersje lub słowniki.");
        }

        db.Languages.Remove(language);
        await db.SaveChangesAsync(ct);
        return Done.Value;
    }

    /// <summary>Kolacja języka trafia później do zapytań sortujących, więc musi istnieć w SQL Serverze.</summary>
    private async Task<bool> CollationExistsAsync(string collation, CancellationToken ct)
        => await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM sys.fn_helpcollations() WHERE [name] = {collation}")
            .SingleAsync(ct) > 0;

    private static LanguageDto ToDto(Language l) => new(l.Code, l.Name, l.Collation);
}
