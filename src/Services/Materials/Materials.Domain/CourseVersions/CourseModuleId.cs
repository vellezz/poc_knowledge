using Materials.Domain.BuildingBlocks;
using Materials.Domain.Courses;

namespace Materials.Domain.CourseVersions;

public readonly record struct CourseModuleId(Guid Value) : IStronglyTypedId<CourseModuleId>
{
    public static CourseModuleId New() => new(Guid.CreateVersion7());

    public static CourseModuleId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
