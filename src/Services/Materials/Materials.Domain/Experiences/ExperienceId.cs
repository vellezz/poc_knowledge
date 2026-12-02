using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Experiences;

/// <summary>Identyfikator wpisu experience.</summary>
public readonly record struct ExperienceId(Guid Value) : IStronglyTypedId
{
    public static ExperienceId New() => new(Guid.CreateVersion7());

    public static ExperienceId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
