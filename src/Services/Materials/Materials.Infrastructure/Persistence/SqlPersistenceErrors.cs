using Materials.Application.BuildingBlocks;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence;

/// <summary><see cref="IPersistenceErrors"/> dla SQL Servera przez EF Core.</summary>
public sealed class SqlPersistenceErrors : IPersistenceErrors
{
    public bool IsConcurrencyLoss(Exception exception) => SqlErrors.IsConcurrencyLoss(exception);

    public bool IsStaleWrite(Exception exception) => exception is DbUpdateConcurrencyException;

    public bool IsUniqueViolation(Exception exception) => exception is DbUpdateException update && SqlErrors.IsUniqueViolation(update);
}
