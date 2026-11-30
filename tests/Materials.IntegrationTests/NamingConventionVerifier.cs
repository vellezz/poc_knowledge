using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Materials.IntegrationTests;

/// <summary>
/// Sprawdza model EF względem konwencji nazewnictwa bazy (vellezz/ef_naming_convention_enforcer, docs/convention.md).
/// Biblioteki enforcera nie używamy; weryfikator czyta wyłącznie publiczne metadane EF, w tym źródło konfiguracji
/// nazwy (<see cref="ConfigurationSource.Explicit"/> = nazwa nadana w Fluent API, nie przez konwencję EF).
/// </summary>
public static partial class NamingConventionVerifier
{
    [GeneratedRegex("^[a-z][a-z0-9]{4}_[a-z0-9_]+$")]
    private static partial Regex TableName();

    [GeneratedRegex("^[a-z_][a-z0-9_]*$")]
    private static partial Regex ColumnName();

    /// <summary>
    /// Zwraca listę naruszeń (pustą, gdy model jest zgodny). Kilka modeli naraz sprawdza dodatkowo
    /// unikalność prefiksów w całym serwisie.
    /// </summary>
    public static IReadOnlyList<string> Verify(params IModel[] models)
    {
        var violations = new List<string>();
        var prefixOwners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var model in models)
            foreach (var entity in model.GetEntityTypes().Where(e => e.BaseType is null))
                VerifyEntity(entity, violations, prefixOwners);

        return violations;
    }

    private static void VerifyEntity(IEntityType entity, List<string> violations, Dictionary<string, string> prefixOwners)
    {
        var name = entity.DisplayName();
        void Add(string message) => violations.Add($"{name}: {message}");

        if (entity is not IConventionEntityType conventionEntity)
        {
            Add("model nie udostępnia metadanych konwencji (oczekiwano modelu projektowego)");
            return;
        }

        var table = entity.GetTableName();
        var schema = entity.GetSchema();
        if (table is null)
        {
            Add("encja nie jest zmapowana na tabelę");
            return;
        }

        if (conventionEntity.GetSchemaConfigurationSource() != ConfigurationSource.Explicit || string.IsNullOrEmpty(schema))
            Add("schemat nie jest nadany jawnie");
        if (conventionEntity.GetTableNameConfigurationSource() != ConfigurationSource.Explicit)
            Add($"nazwa tabeli '{table}' nie jest nadana jawnie");
        if (!TableName().IsMatch(table))
        {
            Add($"nazwa tabeli '{table}' nie pasuje do ^[a-z][a-z0-9]{{4}}_[a-z0-9_]+$");
            return;
        }

        var prefix = table[..5];
        if (prefixOwners.TryGetValue(prefix, out var owner) && owner != table)
            Add($"prefiks '{prefix}' jest już zajęty przez tabelę '{owner}'");
        else
            prefixOwners[prefix] = table;

        var store = StoreObjectIdentifier.Table(table, schema);
        var foreignKeyProperties = entity.GetForeignKeys().SelectMany(fk => fk.Properties).ToHashSet();

        foreach (var property in entity.GetProperties())
        {
            var column = property.GetColumnName(store);
            if (column is null)
                continue;

            if (property is IConventionProperty conventionProperty
                && conventionProperty.GetColumnNameConfigurationSource() != ConfigurationSource.Explicit)
                Add($"nazwa kolumny '{column}' ({property.Name}) nie jest nadana jawnie");
            if (!ColumnName().IsMatch(column))
                Add($"kolumna '{column}' nie pasuje do ^[a-z_][a-z0-9_]*$");
            if (!foreignKeyProperties.Contains(property) && !column.StartsWith(prefix + "_", StringComparison.Ordinal))
                Add($"kolumna '{column}' nie zaczyna się od prefiksu '{prefix}_'");
        }

        VerifyPrimaryKey(entity, table, prefix, store, Add);

        foreach (var fk in entity.GetForeignKeys())
            VerifyForeignKey(fk, prefix, store, Add);

        foreach (var index in entity.GetIndexes())
        {
            var indexName = index.GetDatabaseName();
            if (index is IConventionIndex conventionIndex
                && conventionIndex.GetDatabaseNameConfigurationSource() != ConfigurationSource.Explicit)
                Add($"nazwa indeksu '{indexName}' nie jest nadana jawnie");
            var expected = (index.IsUnique ? "UQ_" : "IX_") + prefix + "_";
            if (indexName is null || !indexName.StartsWith(expected, StringComparison.Ordinal))
                Add($"indeks '{indexName}' powinien zaczynać się od '{expected}'");
        }

        foreach (var check in entity.GetCheckConstraints())
            if (check.Name is null || !check.Name.StartsWith($"CK_{prefix}_", StringComparison.Ordinal))
                Add($"check constraint '{check.Name}' powinien zaczynać się od 'CK_{prefix}_'");
    }

    private static void VerifyPrimaryKey(IEntityType entity, string table, string prefix, StoreObjectIdentifier store, Action<string> add)
    {
        var key = entity.FindPrimaryKey();
        if (key is null)
        {
            add("brak klucza głównego");
            return;
        }

        if (key.Properties.Count != 1 || key.Properties[0].GetColumnName(store) != prefix + "_id")
            add($"klucz główny powinien być jedną kolumną '{prefix}_id'");
        if (key is IConventionKey conventionKey && conventionKey.GetNameConfigurationSource() != ConfigurationSource.Explicit)
            add($"nazwa klucza głównego '{key.GetName()}' nie jest nadana jawnie");
        if (key.GetName() != "PK_" + table)
            add($"klucz główny '{key.GetName()}' powinien nazywać się 'PK_{table}'");
    }

    private static void VerifyForeignKey(IForeignKey fk, string prefix, StoreObjectIdentifier store, Action<string> add)
    {
        var constraint = fk.GetConstraintName();
        if (fk is IConventionForeignKey conventionFk && conventionFk.GetConstraintNameConfigurationSource() != ConfigurationSource.Explicit)
            add($"nazwa klucza obcego '{constraint}' nie jest nadana jawnie");
        if (constraint is null || !constraint.StartsWith($"FK_{prefix}_", StringComparison.Ordinal))
            add($"klucz obcy '{constraint}' powinien zaczynać się od 'FK_{prefix}_'");

        var principalTable = fk.PrincipalEntityType.GetTableName();
        if (principalTable is null)
            return;
        var principalStore = StoreObjectIdentifier.Table(principalTable, fk.PrincipalEntityType.GetSchema());
        for (var i = 0; i < fk.Properties.Count; i++)
        {
            var column = fk.Properties[i].GetColumnName(store);
            var target = fk.PrincipalKey.Properties[i].GetColumnName(principalStore);
            if (column is null || target is null || !column.StartsWith(target, StringComparison.Ordinal))
                add($"kolumna klucza obcego '{column}' powinna zaczynać się od nazwy kolumny docelowej '{target}'");
        }
    }
}
