using Materials.Application.BuildingBlocks;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence;

public sealed class SqlPersistenceErrors : IPersistenceErrors
{
    public bool IsStaleWrite(Exception exception) => exception is DbUpdateConcurrencyException;

    public bool IsUniqueViolation(Exception exception) => exception is DbUpdateException update && SqlErrors.IsUniqueViolation(update);
}
