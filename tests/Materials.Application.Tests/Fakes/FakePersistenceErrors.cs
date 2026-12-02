using Materials.Application.BuildingBlocks;

namespace Materials.Application.Tests.Fakes;

/// <summary>Rozpoznaje wyjątki testowe jako skutki współbieżności tak, jak robi to warstwa danych.</summary>
internal sealed class FakePersistenceErrors : IPersistenceErrors
{
    public bool IsStaleWrite(Exception exception) => exception is StaleWriteException;

    public bool IsUniqueViolation(Exception exception) => exception is DuplicateKeyException;

    public bool IsDeadlockVictim(Exception exception) => exception is DeadlockException;
}
