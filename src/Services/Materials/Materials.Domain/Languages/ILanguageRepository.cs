using Materials.Domain.Codes;

namespace Materials.Domain.Languages;

public interface ILanguageRepository
{
    Task<Language?> FindAsync(LanguageCode code, CancellationToken ct);

    void Add(Language language);

    void Remove(Language language);

    Task<bool> IsInUseAsync(Language language, CancellationToken ct);

    Task<bool> CollationExistsAsync(Collation collation, CancellationToken ct);
}
