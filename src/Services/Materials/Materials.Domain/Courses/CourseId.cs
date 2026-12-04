using Materials.Domain.BuildingBlocks;
using Materials.Domain.CourseVersions;

namespace Materials.Domain.Courses;

public readonly record struct CourseId(Guid Value) : IStronglyTypedId<CourseId>, IComparable<CourseId>
{
    public static CourseId New() => new(Guid.CreateVersion7());

    public static CourseId From(Guid value) => new(value);

    public int CompareTo(CourseId other) => Value.CompareTo(other.Value);

    public static explicit operator Guid(CourseId id) => id.Value;

    public override string ToString() => Value.ToString();
}
