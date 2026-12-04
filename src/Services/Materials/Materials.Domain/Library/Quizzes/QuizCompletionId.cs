using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Quizzes;

public readonly record struct QuizCompletionId(Guid Value) : IStronglyTypedId<QuizCompletionId>
{
    public static QuizCompletionId New() => new(Guid.CreateVersion7());

    public static QuizCompletionId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
