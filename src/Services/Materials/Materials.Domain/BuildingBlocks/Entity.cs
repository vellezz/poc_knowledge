namespace Materials.Domain.BuildingBlocks;

/// <summary>Encja z tożsamością typu <typeparamref name="TId"/> (silnie typowany identyfikator).</summary>
public abstract class Entity<TId>
    where TId : struct, IEquatable<TId>
{
    protected Entity()
    {
    }

    protected Entity(TId id) => Id = id;

    public TId Id { get; private set; }
}
