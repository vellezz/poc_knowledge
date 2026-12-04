using System.Diagnostics.CodeAnalysis;

namespace Materials.Domain.BuildingBlocks;

public record Result : IResultFactory<Result>
{
    protected Result(Failure? failure) => Failure = failure;

    public Failure? Failure { get; }

    [MemberNotNullWhen(false, nameof(Failure))]
    public bool IsSuccess => Failure is null;

    public bool TryGetFailure([NotNullWhen(true)] out Failure? failure)
    {
        failure = Failure;
        return failure is not null;
    }

    public static Result Success() => new((Failure?)null);

    public static Result Fail(Failure failure) => new(failure);

    static Result IResultFactory<Result>.FromFailure(Failure failure) => Fail(failure);

    public static implicit operator Result(Failure failure) => Fail(failure);
}
