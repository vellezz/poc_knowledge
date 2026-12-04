using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Checklists;

public readonly record struct ChecklistStateId(Guid Value) : IStronglyTypedId<ChecklistStateId>
{
    public static ChecklistStateId New() => new(Guid.CreateVersion7());

    public static ChecklistStateId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
