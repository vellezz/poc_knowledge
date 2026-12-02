using Materials.Domain.Codes;

namespace Materials.Domain.ContentVersions;

/// <summary>Experience, do którego należy wersja materiału (kod ze słownika experience).</summary>
public sealed class VersionExperience
{
    private VersionExperience()
    {
    }

    internal VersionExperience(ExperienceCode code) => Code = code;

    public ExperienceCode Code { get; private set; }
}
