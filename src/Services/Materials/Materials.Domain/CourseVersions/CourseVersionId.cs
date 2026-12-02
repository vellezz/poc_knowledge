using Materials.Domain.BuildingBlocks;
using Materials.Domain.Courses;

namespace Materials.Domain.CourseVersions;

/// <summary>Identyfikator wersji kursu.</summary>
public readonly record struct CourseVersionId(Guid Value) : IStronglyTypedId
{
    public static CourseVersionId New() => new(Guid.CreateVersion7());

    public static CourseVersionId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
