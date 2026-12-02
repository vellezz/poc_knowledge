using Materials.Domain.Codes;

namespace Materials.Infrastructure.Features.Reading;

/// <summary>
/// Czytelnik po sprawdzeniu parametrów żądania (<see cref="ReaderDictionary.CheckAsync"/>): experience i język ze słowników
/// oraz kolacja języka (sortowanie po tytule).
/// </summary>
internal sealed record ReaderContext(ExperienceCode Experience, LanguageCode Language, string Collation);
