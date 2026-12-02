using Materials.Domain.BuildingBlocks;
using Materials.Domain.Courses;

namespace Materials.Domain.CourseVersions;

/// <summary>Identyfikator modułu kursu.</summary>
public readonly record struct CourseModuleId(Guid Value) : IStronglyTypedId
{
    public static CourseModuleId New() => new(Guid.CreateVersion7());

    public static CourseModuleId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
