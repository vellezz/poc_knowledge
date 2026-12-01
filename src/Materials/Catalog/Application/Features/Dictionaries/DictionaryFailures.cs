using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Features.Dictionaries;

/// <summary>Odpowiedzi 404 słowników (klucz z adresu żądania, tak jak go podano).</summary>
internal static class DictionaryFailures
{
    public static Failure TagNotFound(string code, string language) => Failure.NotFound($"Tag '{code}' ({language}) nie istnieje.");

    public static Failure PersonNotFound(string code, string language) => Failure.NotFound($"Osoba '{code}' ({language}) nie istnieje.");

    public static Failure TermNotFound(string code, string language) => Failure.NotFound($"Pojęcie '{code}' ({language}) nie istnieje.");

    public static Failure ExperienceNotFound(string code) => Failure.NotFound($"Experience '{code}' nie istnieje.");

    public static Failure LanguageNotFound(string code) => Failure.NotFound($"Język '{code}' nie istnieje.");
}
