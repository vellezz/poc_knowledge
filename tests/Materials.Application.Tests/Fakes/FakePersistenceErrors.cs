using Materials.Application.BuildingBlocks;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakePersistenceErrors : IPersistenceErrors
{
    public bool IsStaleWrite(Exception exception) => exception is StaleWriteException;

    public bool IsUniqueViolation(Exception exception) => exception is DuplicateKeyException;
}
