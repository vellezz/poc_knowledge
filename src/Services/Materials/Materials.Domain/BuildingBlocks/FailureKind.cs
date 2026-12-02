namespace Materials.Domain.BuildingBlocks;

/// <summary>Rodzaj oczekiwanej porażki przypadku użycia; host tłumaczy go na status HTTP.</summary>
public enum FailureKind
{
    /// <summary>Dane wejściowe nie przeszły walidacji (422).</summary>
    Validation,

    /// <summary>Wskazany zasób nie istnieje (404).</summary>
    NotFound,

    /// <summary>Konflikt stanu albo współbieżności (409).</summary>
    Conflict,

    /// <summary>Żądanie jest źle zbudowane, np. nieczytelny kursor (400).</summary>
    BadRequest,

    /// <summary>Rola nie pozwala na operację (403).</summary>
    Forbidden,

    /// <summary>Operacja wymaga użytkownika, a token go nie wskazuje (401).</summary>
    Unauthorized,

    /// <summary>Chwilowo nie da się wykonać operacji, klient ma ją ponowić (503 z <c>Retry-After</c>).</summary>
    Unavailable,
}
