using Materials.Domain.Courses;
using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.CourseVersions;

/// <summary>Identyfikator lekcji (stabilny między zapisami szkicu, gdy lekcja zostaje w module).</summary>
public readonly record struct LessonId(Guid Value) : IStronglyTypedId
{
    public static LessonId New() => new(Guid.CreateVersion7());

    public static LessonId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
