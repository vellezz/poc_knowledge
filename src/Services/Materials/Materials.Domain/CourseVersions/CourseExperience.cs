using Materials.Domain.Codes;

namespace Materials.Domain.CourseVersions;

/// <summary>Experience, do którego należy wersja kursu (kod ze słownika experience).</summary>
public sealed class CourseExperience
{
    private CourseExperience()
    {
    }

    internal CourseExperience(ExperienceCode code) => Code = code;

    public ExperienceCode Code { get; private set; }
}
