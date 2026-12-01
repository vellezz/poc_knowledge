using Materials.Catalog.Domain.Courses;
namespace Materials.Catalog.Domain.CourseVersions;

/// <summary>Experience, do którego należy wersja kursu (kod ze słownika experience).</summary>
public sealed class CourseExperience
{
    private CourseExperience()
    {
        Code = string.Empty;
    }

    internal CourseExperience(string code) => Code = code;

    public string Code { get; private set; }
}
