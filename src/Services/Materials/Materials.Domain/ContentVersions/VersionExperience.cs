using Materials.Domain.Codes;

namespace Materials.Domain.ContentVersions;

public sealed class VersionExperience
{
    private VersionExperience()
    {
    }

    internal VersionExperience(ExperienceCode code) => Code = code;

    public ExperienceCode Code { get; private set; }
}
