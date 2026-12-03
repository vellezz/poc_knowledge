using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Favorites;

public readonly record struct FavoriteId(Guid Value) : IStronglyTypedId<FavoriteId>
{
    public static FavoriteId New() => new(Guid.CreateVersion7());

    public static FavoriteId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
