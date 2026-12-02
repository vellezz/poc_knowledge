namespace Materials.Domain.BuildingBlocks;

public interface IStronglyTypedId
{
    Guid Value { get; }
}
