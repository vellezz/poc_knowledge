namespace Materials.Domain.BuildingBlocks;

/// <summary>Silnie typowany identyfikator oparty na GUID-zie (w bazie kolumna <c>uniqueidentifier</c>).</summary>
public interface IStronglyTypedId
{
    Guid Value { get; }
}
