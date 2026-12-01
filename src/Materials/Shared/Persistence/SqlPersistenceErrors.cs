using Materials.Shared.Application;
using Materials.Shared.Domain;
using Microsoft.EntityFrameworkCore;

namespace Materials.Shared.Persistence;

/// <summary><see cref="IPersistenceErrors"/> dla SQL Servera przez EF Core; reguły unikalności mapuje na nazwy indeksów.</summary>
public sealed class SqlPersistenceErrors(IEnumerable<UniqueRuleIndex> indexes) : IPersistenceErrors
{
    private readonly Dictionary<UniqueRule, string> _indexes = indexes.ToDictionary(i => i.Rule, i => i.IndexName);

    public bool IsConcurrencyLoss(Exception exception) => SqlErrors.IsConcurrencyLoss(exception);

    public bool IsStaleWrite(Exception exception) => exception is DbUpdateConcurrencyException;

    public bool IsUniqueViolation(Exception exception) => exception is DbUpdateException update && SqlErrors.IsUniqueViolation(update);

    public bool IsUniqueViolation(Exception exception, UniqueRule rule)
        => exception is DbUpdateException update
           && SqlErrors.IsUniqueViolation(update, _indexes.TryGetValue(rule, out var index)
               ? index
               : throw new InvalidOperationException($"Reguła unikalności '{rule.Name}' nie ma przypisanego indeksu."));
}
