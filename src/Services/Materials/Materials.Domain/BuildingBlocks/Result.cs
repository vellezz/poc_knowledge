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

    /// <summary>Chwilowo nie da się wykonać operacji, klient ma ją ponowić (503 z <c>Retry-After</c>).</summary>
    Unavailable,
}

/// <summary>
/// Pojedynczy błąd walidacji: stały kod, opis oraz miejsce — numer linii treści (błędy markdownu)
/// albo ścieżka pola komendy (np. <c>followUps[0].code</c>).
/// </summary>
public sealed record ValidationError(string Code, string Message, int? Line = null, string? Field = null)
{
    public static ValidationError ForField(string field, string code, string message) => new(code, message, Field: field);

    public static ValidationError ForLine(int line, string code, string message) => new(code, message, Line: line);
}

/// <summary>
/// Oczekiwana porażka: rodzaj, stały kod maszynowy, opis, lista błędów (walidacja albo konflikt wynikający z danych)
/// i dodatkowe pola odpowiedzi (np. lista kodów, które blokują operację).
/// </summary>
public sealed record Failure(
    FailureKind Kind, string Code, string Message, IReadOnlyList<ValidationError> Errors,
    IReadOnlyDictionary<string, object>? Details = null)
{
    public const string ValidationFailedCode = "validation_failed";
    public const string NotFoundCode = "not_found";
    public const string ForbiddenCode = "forbidden";

    public static Failure Validation(IReadOnlyList<ValidationError> errors)
        => new(FailureKind.Validation, ValidationFailedCode, "Dane nie przeszły walidacji.", errors);

    public static Failure Validation(ValidationError error) => Validation([error]);

    public static Failure NotFound(string message) => new(FailureKind.NotFound, NotFoundCode, message, []);

    public static Failure Conflict(string code, string message) => new(FailureKind.Conflict, code, message, []);

    public static Failure Conflict(string code, string message, IReadOnlyList<ValidationError> errors)
        => new(FailureKind.Conflict, code, message, errors);

    public static Failure Conflict(string code, string message, string detailKey, object detailValue)
        => new(FailureKind.Conflict, code, message, [], new Dictionary<string, object> { [detailKey] = detailValue });

    public static Failure Forbidden(string message) => new(FailureKind.Forbidden, ForbiddenCode, message, []);

    public static Failure BadRequest(string code, string message) => new(FailureKind.BadRequest, code, message, []);

    public static Failure Unavailable(string code, string message) => new(FailureKind.Unavailable, code, message, []);
}

/// <summary>Wartość sukcesu przypadku użycia, który nic nie zwraca.</summary>
public sealed record Done
{
    public static readonly Done Value = new();

    private Done()
    {
    }
}

/// <summary>Wynik operacji „utwórz albo nadpisz”: wartość i to, czy powstał nowy rekord.</summary>
public sealed record Upserted<T>(T Value, bool Created);

/// <summary>Wynik przypadku użycia: wartość albo oczekiwana porażka (bez wyjątków dla przewidzianych sytuacji).</summary>
public sealed class Result<T> : IOutcome<Result<T>>
{
    private readonly Lazy<T>? _value;

    private Result(Lazy<T>? value, Failure? failure)
    {
        _value = value;
        Failure = failure;
    }

    public Failure? Failure { get; }

    public bool IsSuccess => Failure is null;

    public T Value => IsSuccess ? _value!.Value : throw new InvalidOperationException($"Wynik jest porażką: {Failure!.Code}.");

    public static Result<T> Success(T value) => new(new Lazy<T>(value), null);

    public static Result<T> Fail(Failure failure) => new(null, failure);

    /// <summary>Wartość sukcesu przekształcona przez <paramref name="map"/>; porażka przechodzi bez zmian.</summary>
    public Result<TOut> Map<TOut>(Func<T, TOut> map) => IsSuccess ? map(Value) : Result<TOut>.Fail(Failure!);

    /// <summary>
    /// Jak <see cref="Map"/>, ale wartość powstaje dopiero przy pierwszym odczycie <see cref="Value"/> (raz). Dla wyniku
    /// komendy, który opisuje agregat po zapisie: handler kończy pracę przed zapisem, a np. znacznik współbieżności wiersza
    /// nadaje dopiero baza.
    /// </summary>
    public Result<TOut> MapOnRead<TOut>(Func<T, TOut> map)
    {
        if (!IsSuccess)
        {
            return Result<TOut>.Fail(Failure!);
        }

        var value = Value;
        return new Result<TOut>(new Lazy<TOut>(() => map(value)), null);
    }

    public static implicit operator Result<T>(T value) => Success(value);

    public static implicit operator Result<T>(Failure failure) => Fail(failure);
}
