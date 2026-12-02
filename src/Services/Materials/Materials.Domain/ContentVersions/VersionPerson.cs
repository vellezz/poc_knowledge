using Materials.Domain.Common;
using Materials.Domain.Contents;

namespace Materials.Domain.ContentVersions;

/// <summary>Osoba w podpisie wersji materiału, na pozycji <see cref="Order"/>.</summary>
public sealed class VersionPerson
{
    private VersionPerson()
    {
        Code = string.Empty;
    }

    internal VersionPerson(string code, PersonRole role, int order)
    {
        Code = code;
        Role = role;
        Order = order;
    }

    public string Code { get; private set; }

    public PersonRole Role { get; private set; }

    public int Order { get; private set; }
}
