namespace Materials.Application.BuildingBlocks;

public interface IPersistenceErrors
{
    bool IsStaleWrite(Exception exception);

    bool IsUniqueViolation(Exception exception);
}
