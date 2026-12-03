using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Learners;

public readonly record struct LearnerId(Guid Value) : IStronglyTypedId<LearnerId>
{
    public static LearnerId New() => new(Guid.CreateVersion7());

    public static LearnerId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
