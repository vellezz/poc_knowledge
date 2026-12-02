using Materials.Domain.BuildingBlocks;
using Materials.Domain.CourseVersions;

namespace Materials.Domain.Courses;

/// <summary>Identyfikator kursu.</summary>
public readonly record struct CourseId(Guid Value) : IStronglyTypedId
{
    public static CourseId New() => new(Guid.CreateVersion7());

    public static CourseId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
