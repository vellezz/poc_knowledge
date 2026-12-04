using Materials.Domain.Codes;

namespace Materials.Domain.ContentVersions;

public sealed class VersionTag
{
    private VersionTag()
    {
    }

    internal VersionTag(DictionaryCode code) => Code = code;

    public DictionaryCode Code { get; private set; }
}
