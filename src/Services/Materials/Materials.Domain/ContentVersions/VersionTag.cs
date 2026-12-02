using Materials.Domain.Contents;
namespace Materials.Domain.ContentVersions;

public sealed class VersionTag
{
    private VersionTag()
    {
        Code = string.Empty;
    }

    internal VersionTag(string code) => Code = code;

    public string Code { get; private set; }
}
