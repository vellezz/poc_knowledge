using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.BuildingBlocks.RequestCodes;

/// <summary>
/// Sprawdzenie jawnych parametrów żądania czytelnika przed handlerem, w tej kolejności: <paramref name="Experience"/>
/// (brak, zły format albo kod spoza słownika → 400 <c>invalid_experience</c>), potem — gdy
/// <paramref name="LanguageRequired"/> — <paramref name="Language"/> (→ 400 <c>invalid_language</c>). Słowniki zna
/// Katalog, który obsługuje to zapytanie.
/// </summary>
/// <param name="Experience">Kod experience z parametru <c>experience</c>.</param>
/// <param name="Language">Kod języka z parametru <c>language</c>.</param>
/// <param name="LanguageRequired">Czy żądanie wymaga języka (odczyty tak, zapis zdarzeń nie).</param>
public sealed record CheckRequestCodes(string? Experience, string? Language, bool LanguageRequired) : IRequest<Result<Done>>;
