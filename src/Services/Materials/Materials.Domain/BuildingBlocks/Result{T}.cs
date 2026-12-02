using System.Diagnostics.CodeAnalysis;

namespace Materials.Domain.BuildingBlocks;

/// <summary>Outcome with a value: the value or an expected failure. The value is read only through <see cref="TryGetValue"/>.</summary>
public sealed record Result<T> : Result, IResultFactory<Result<T>>
{
    private readonly T? _value;

    private Result(T value)
        : base((Failure?)null) => _value = value;

    private Result(Failure failure)
        : base(failure)
    {
    }

    public bool TryGetValue([MaybeNullWhen(false)] out T value, [NotNullWhen(false)] out Failure? failure)
    {
        value = IsSuccess ? _value! : default;
        failure = Failure;
        return IsSuccess;
    }

    public static Result<T> Success(T value) => new(value);

    public static new Result<T> Fail(Failure failure) => new(failure);

    static Result<T> IResultFactory<Result<T>>.FromFailure(Failure failure) => Fail(failure);

    public static implicit operator Result<T>(T value) => Success(value);

    public static implicit operator Result<T>(Failure failure) => Fail(failure);
}
