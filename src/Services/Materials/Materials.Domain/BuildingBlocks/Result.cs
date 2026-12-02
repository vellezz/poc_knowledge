using System.Diagnostics.CodeAnalysis;

namespace Materials.Domain.BuildingBlocks;

/// <summary>
/// Outcome without a value: success or an expected failure. A failure converts implicitly, so a guard is one line:
/// <c>if (…) return XErrors.Y;</c>.
/// </summary>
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
