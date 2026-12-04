using Materials.Domain.Codes;

namespace Materials.Domain.CourseVersions;

public sealed class CourseExperience
{
    private CourseExperience()
    {
    }

    internal CourseExperience(ExperienceCode code) => Code = code;

    public ExperienceCode Code { get; private set; }
}
