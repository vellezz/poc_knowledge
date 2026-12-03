using Materials.Domain.BuildingBlocks;
using Materials.Domain.Courses;

namespace Materials.Domain.CourseVersions;

public readonly record struct CourseVersionId(Guid Value) : IStronglyTypedId<CourseVersionId>
{
    public static CourseVersionId New() => new(Guid.CreateVersion7());

    public static CourseVersionId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
