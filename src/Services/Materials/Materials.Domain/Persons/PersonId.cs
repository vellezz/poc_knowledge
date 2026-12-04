using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Persons;

public readonly record struct PersonId(Guid Value) : IStronglyTypedId<PersonId>, IComparable<PersonId>
{
    public static PersonId New() => new(Guid.CreateVersion7());

    public static PersonId From(Guid value) => new(value);

    public int CompareTo(PersonId other) => Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString();
}
