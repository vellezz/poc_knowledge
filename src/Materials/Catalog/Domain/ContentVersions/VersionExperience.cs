using Materials.Catalog.Domain.Contents;
namespace Materials.Catalog.Domain.ContentVersions;

/// <summary>Experience, do którego należy wersja materiału (kod ze słownika experience).</summary>
public sealed class VersionExperience
{
    private VersionExperience()
    {
        Code = string.Empty;
    }

    internal VersionExperience(string code) => Code = code;

    public string Code { get; private set; }
}
