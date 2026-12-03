using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Experiences;

public readonly record struct ExperienceId(Guid Value) : IStronglyTypedId<ExperienceId>
{
    public static ExperienceId New() => new(Guid.CreateVersion7());

    public static ExperienceId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
