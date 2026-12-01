namespace Materials.Shared.Http;

/// <summary>
/// Kształt każdej odpowiedzi błędu (<c>application/problem+json</c>, RFC 7807) — tylko do opisu kontraktu w OpenAPI;
/// odpowiedzi buduje <see cref="ApiProblems"/>. Odpowiedź może nieść inne pola dodatkowe (np. kody blokujące usunięcie).
/// </summary>
public sealed class ProblemResponse
{
    /// <summary>Adres opisu typu problemu.</summary>
    public string? Type { get; init; }

    /// <summary>Krótki opis statusu.</summary>
    public string? Title { get; init; }

    /// <summary>Status HTTP.</summary>
    public required int Status { get; init; }

    /// <summary>Opis dla człowieka (nie do rozgałęziania logiki).</summary>
    public string? Detail { get; init; }

    /// <summary>Adres żądania, jeśli podany.</summary>
    public string? Instance { get; init; }

    /// <summary>Stały kod maszynowy błędu (np. <c>invalid_language</c>, <c>validation_failed</c>).</summary>
    public required string Code { get; init; }

    /// <summary>Identyfikator śladu żądania.</summary>
    public string? TraceId { get; init; }

    /// <summary>Lista błędów: zawsze przy 422 <c>validation_failed</c>, czasem przy 409.</summary>
    public IReadOnlyList<ApiError>? Errors { get; init; }
}
