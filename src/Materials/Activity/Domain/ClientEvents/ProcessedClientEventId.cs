using Materials.Shared.Domain;

namespace Materials.Activity.Domain.ClientEvents;

public readonly record struct ProcessedClientEventId(Guid Value) : IStronglyTypedId
{
    public static ProcessedClientEventId New() => new(Guid.CreateVersion7());

    public static ProcessedClientEventId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
