using Materials.Shared.Domain;

namespace Materials.Activity.Domain.Checklists;

public readonly record struct ChecklistStateId(Guid Value) : IStronglyTypedId
{
    public static ChecklistStateId New() => new(Guid.CreateVersion7());

    public static ChecklistStateId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
