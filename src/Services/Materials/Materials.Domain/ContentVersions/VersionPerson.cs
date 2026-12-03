using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.ContentVersions;

public sealed class VersionPerson
{
    private VersionPerson()
    {
    }

    internal VersionPerson(DictionaryCode code, PersonRole role, int order)
    {
        Code = code;
        Role = role;
        Order = order;
    }

    public DictionaryCode Code { get; private set; }

    public PersonRole Role { get; private set; }

    public int Order { get; private set; }
}
