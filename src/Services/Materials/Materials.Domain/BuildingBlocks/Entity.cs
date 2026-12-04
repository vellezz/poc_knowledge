namespace Materials.Domain.BuildingBlocks;

public abstract class Entity<TId>
    where TId : struct, IEquatable<TId>
{
    protected Entity()
    {
    }

    protected Entity(TId id) => Id = id;

    public TId Id { get; private set; }
}
