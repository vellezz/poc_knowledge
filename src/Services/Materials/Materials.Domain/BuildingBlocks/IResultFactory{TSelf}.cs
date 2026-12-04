namespace Materials.Domain.BuildingBlocks;

public interface IResultFactory<TSelf>
    where TSelf : IResultFactory<TSelf>
{
    static abstract TSelf FromFailure(Failure failure);
}
