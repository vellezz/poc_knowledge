using Materials.Domain.BuildingBlocks;
using Materials.Domain.Courses;

namespace Materials.Domain.CourseVersions;

public readonly record struct CourseVersionId(Guid Value) : IStronglyTypedId<CourseVersionId>, IComparable<CourseVersionId>
{
    public static CourseVersionId New() => new(Guid.CreateVersion7());

    public static CourseVersionId From(Guid value) => new(value);

    public int CompareTo(CourseVersionId other) => Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString();
}
