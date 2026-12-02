using System.Diagnostics.CodeAnalysis;

namespace Materials.Domain.BuildingBlocks;

/// <summary>Wynik przypadku użycia z wartością: wartość albo oczekiwana porażka.</summary>
public sealed class Result<T> : Result, IResultFactory<Result<T>>
{
    private readonly T? _value;

    private Result(T value)
        : base(null) => _value = value;

    private Result(Failure failure)
        : base(failure)
    {
    }

    public T Value => IsSuccess ? _value! : throw new InvalidOperationException($"Wynik jest porażką: {Failure.Code}.");

    /// <summary>Wartość sukcesu albo porażka — jedyny sposób odczytu wyniku w handlerze (np. nowy agregat do dodania).</summary>
    public bool TryGetValue([MaybeNullWhen(false)] out T value, [NotNullWhen(false)] out Failure? failure)
    {
        value = IsSuccess ? _value! : default;
        failure = Failure;
        return IsSuccess;
    }

    public static Result<T> Success(T value) => new(value);

    public static new Result<T> Fail(Failure failure) => new(failure);

    static Result<T> IResultFactory<Result<T>>.FromFailure(Failure failure) => Fail(failure);

    /// <summary>Wartość sukcesu przekształcona przez <paramref name="map"/>; porażka przechodzi bez zmian.</summary>
    public Result<TOut> Map<TOut>(Func<T, TOut> map) => IsSuccess ? map(Value) : Result<TOut>.Fail(Failure);

    public static implicit operator Result<T>(T value) => Success(value);

    public static implicit operator Result<T>(Failure failure) => Fail(failure);
}
