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
    /// unikalność prefiksów w całym serwisie. Tabele outboxa i inboxa MassTransit zachowują nazwy biblioteki (decyzja) i nie
    /// są sprawdzane.
    /// </summary>
    public static IReadOnlyList<string> Verify(params IModel[] models)
    {
        var violations = new List<string>();
        var prefixOwners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var model in models)
            foreach (var entity in model.GetEntityTypes().Where(e => e.BaseType is null && !IsMassTransit(e)))
                VerifyEntity(entity, violations, prefixOwners);

        return violations;
    }

    /// <summary>Encja outboxa albo inboxa MassTransit (<c>InboxState</c>, <c>OutboxMessage</c>, <c>OutboxState</c>).</summary>
    public static bool IsMassTransit(IEntityType entity) => entity.ClrType.Namespace?.StartsWith("MassTransit", StringComparison.Ordinal) == true;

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
        var qualifiedName = $"{schema}.{table}";
        if (prefixOwners.TryGetValue(prefix, out var owner) && owner != qualifiedName)
            Add($"prefiks '{prefix}' jest już zajęty przez tabelę '{owner}'");
        else
            prefixOwners[prefix] = qualifiedName;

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
            if ((property.ClrType == typeof(DateTimeOffset) || property.ClrType == typeof(DateTimeOffset?))
                && !string.Equals(property.GetColumnType(), "datetime2", StringComparison.OrdinalIgnoreCase))
                Add($"kolumna czasu '{column}' ({property.Name}) ma typ '{property.GetColumnType()}', a powinna mieć 'datetime2' (UTC)");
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
            var expected = (index.IsUnique ? "UQ_" : "IX_") + prefix + "_" + string.Join("_", index.Properties.Select(p => p.GetColumnName(store)));
            if (!MatchesWithOptionalSuffix(indexName, expected))
                Add($"indeks '{indexName}' powinien nazywać się '{expected}' z opcjonalnym sufiksem '_<opis>'");
        }

        var columns = entity.GetProperties().Select(p => p.GetColumnName(store)).OfType<string>().ToList();
        foreach (var check in entity.GetCheckConstraints())
        {
            var rest = check.Name is not null && check.Name.StartsWith($"CK_{prefix}_", StringComparison.Ordinal)
                ? check.Name[$"CK_{prefix}_".Length..]
                : null;
            if (rest is null || !columns.Any(c => MatchesWithOptionalSuffix(rest, c)))
                Add($"check constraint '{check.Name}' powinien zaczynać się od 'CK_{prefix}_<kolumna tabeli>'");
        }

        foreach (var property in entity.GetProperties())
        {
            // Wartość domyślna zadana jawnie (HasDefaultValue / HasDefaultValueSql); sama wartość CLR-owa EF nie wystarcza.
            if (property is not IConventionProperty conv
                || (conv.GetDefaultValueConfigurationSource() != ConfigurationSource.Explicit
                    && conv.GetDefaultValueSqlConfigurationSource() != ConfigurationSource.Explicit))
                continue;
            var column = property.GetColumnName(store);
            var expected = $"DF_{prefix}_{column}";
            if (property.GetDefaultConstraintName() != expected)
                Add($"default constraint kolumny '{column}' powinien nazywać się '{expected}' (jest '{property.GetDefaultConstraintName()}')");
        }
    }

    /// <summary>Nazwa równa wzorcowi albo wzorzec + "_" + niepusty opis.</summary>
    private static bool MatchesWithOptionalSuffix(string? name, string expected)
        => name is not null && (name == expected || name.StartsWith(expected + "_", StringComparison.Ordinal));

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
        var firstTarget = fk.PrincipalEntityType.GetTableName() is { } tn
            ? fk.PrincipalKey.Properties[0].GetColumnName(StoreObjectIdentifier.Table(tn, fk.PrincipalEntityType.GetSchema()))
            : null;
        if (!MatchesWithOptionalSuffix(constraint, $"FK_{prefix}_{firstTarget}"))
            add($"klucz obcy '{constraint}' powinien nazywać się 'FK_{prefix}_{firstTarget}' z opcjonalnym sufiksem '_<typ relacji>'");

        var principalTable = fk.PrincipalEntityType.GetTableName();
        if (principalTable is null)
            return;
        var principalStore = StoreObjectIdentifier.Table(principalTable, fk.PrincipalEntityType.GetSchema());
        for (var i = 0; i < fk.Properties.Count; i++)
        {
            var column = fk.Properties[i].GetColumnName(store);
            var target = fk.PrincipalKey.Properties[i].GetColumnName(principalStore);
            // A dictionary code (alternate key) is a value the row owns, so its column keeps the row's own prefix.
            if (!fk.PrincipalKey.IsPrimaryKey())
            {
                if (column is null || !column.StartsWith(prefix + "_", StringComparison.Ordinal))
                    add($"kolumna klucza obcego do klucza alternatywnego '{column}' powinna mieć prefiks '{prefix}_'");
                continue;
            }

            if (column is null || target is null || !MatchesWithOptionalSuffix(column, target))
                add($"kolumna klucza obcego '{column}' powinna zaczynać się od nazwy kolumny docelowej '{target}'");
        }
    }
}
