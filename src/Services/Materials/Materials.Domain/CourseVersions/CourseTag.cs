using Materials.Domain.Courses;
namespace Materials.Domain.CourseVersions;

public sealed class CourseTag
{
    private CourseTag()
    {
        Code = string.Empty;
    }

    internal CourseTag(string code) => Code = code;

    public string Code { get; private set; }
}
