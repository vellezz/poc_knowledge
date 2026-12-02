using System.Diagnostics.CodeAnalysis;

namespace Materials.Domain.BuildingBlocks;

/// <summary>
/// Wynik operacji bez wartości: sukces albo oczekiwana porażka (bez wyjątków dla przewidzianych sytuacji). Porażka
/// zamienia się na wynik niejawnie, więc metoda agregatu kończy strażnika jedną linią: <c>if (…) return XErrors.Y;</c>.
/// </summary>
public class Result : IResultFactory<Result>
{
    protected Result(Failure? failure) => Failure = failure;

    public Failure? Failure { get; }

    [MemberNotNullWhen(false, nameof(Failure))]
    public bool IsSuccess => Failure is null;

    /// <summary>
    /// Porażka albo nic — odpowiednik <see cref="Result{T}.TryGetValue"/> dla wyniku bez wartości. Czyta go ten, kto wynik
    /// tłumaczy na coś innego (np. partia zdarzeń klienta na status zdarzenia), a nie handler, który wynik agregatu tylko zwraca.
    /// </summary>
    public bool TryGetFailure([NotNullWhen(true)] out Failure? failure)
    {
        failure = Failure;
        return failure is not null;
    }

    public static Result Success() => new(null);

    public static Result Fail(Failure failure) => new(failure);

    static Result IResultFactory<Result>.FromFailure(Failure failure) => Fail(failure);

    public static implicit operator Result(Failure failure) => Fail(failure);
}
