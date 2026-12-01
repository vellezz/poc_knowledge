using Materials.Shared.Domain;

namespace Materials.Activity.Domain.Ratings;

public readonly record struct ContentRatingId(Guid Value) : IStronglyTypedId
{
    public static ContentRatingId New() => new(Guid.CreateVersion7());

    public static ContentRatingId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
