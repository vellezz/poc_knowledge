using Materials.Catalog.Domain.Contents;
namespace Materials.Catalog.Domain.ContentVersions;

/// <summary>Tag wersji materiału (kod ze słownika tagów w języku wersji).</summary>
public sealed class VersionTag
{
    private VersionTag()
    {
        Code = string.Empty;
    }

    internal VersionTag(string code) => Code = code;

    public string Code { get; private set; }
}
