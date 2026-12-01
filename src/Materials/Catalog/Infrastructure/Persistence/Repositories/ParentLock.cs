using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Materials.Catalog.Infrastructure.Persistence.Repositories;

/// <summary>
/// Współdzielona blokada wiersza żywego rodzica (materiału albo kursu) do końca transakcji: <c>SELECT … WITH (HOLDLOCK)</c>
/// na identyfikatorze i fladze usunięcia. Nazwy tabeli i kolumn pochodzą z modelu EF.
/// </summary>
internal static class ParentLock
{
    public static async Task<bool> AcquireSharedAsync<TParent>(DbContext db, Guid parentId, string idProperty, string deletedProperty, CancellationToken ct)
    {
        var entity = db.Model.FindEntityType(typeof(TParent))
                     ?? throw new InvalidOperationException($"{db.GetType().Name} nie mapuje {typeof(TParent).Name}.");
        var table = StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema());
        var id = entity.FindProperty(idProperty)!.GetColumnName(table);
        var deleted = entity.FindProperty(deletedProperty)!.GetColumnName(table);

#pragma warning disable EF1002 // SQL składany wyłącznie z nazw z modelu EF (cytowanych); identyfikator jest parametrem.
        var rows = await db.Database
            .SqlQueryRaw<int>($"SELECT 1 AS [Value] FROM [{table.Schema}].[{table.Name}] WITH (HOLDLOCK) WHERE [{id}] = {{0}} AND [{deleted}] = 0", parentId)
            .ToListAsync(ct);
#pragma warning restore EF1002
        return rows.Count > 0;
    }
}
