using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Ratings;

public readonly record struct ContentRatingId(Guid Value) : IStronglyTypedId<ContentRatingId>
{
    public static ContentRatingId New() => new(Guid.CreateVersion7());

    public static ContentRatingId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
