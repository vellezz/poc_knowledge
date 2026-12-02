using Materials.Infrastructure.Persistence.Library;
using Materials.Infrastructure.Persistence.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Materials.IntegrationTests;

/// <summary>
/// Modele EF kontekstów bez połączenia z bazą: zbiór encji każdego kontekstu (konfiguracja w złym folderze nie może po cichu
/// dołączyć do kontekstu ani z niego wypaść), zgodność modeli zapisu katalogu i Aktywności ze schematem, którego właścicielem jest
/// <see cref="CatalogDbContext"/> / <see cref="ActivityDbContext"/>, w obie strony (tabele, kolumny, typy, konwertery, nullowalność, wartości domyślne, collation, klucze obce
/// z zachowaniem przy usuwaniu, indeksy unikalne z filtrami), oraz to, co model zapisu przejmuje z konfiguracji bazy kontekstu.
/// </summary>
public class PersistenceModelTests
{
    private const string FakeConnection = "Server=localhost;Database=model-test;Trusted_Connection=True;TrustServerCertificate=True";

    [Fact]
    public void Each_context_maps_exactly_its_entity_set()
    {
        const string read = "Materials.Infrastructure.Persistence.Catalog.ReadModel.";
        EntityNames(Model<CatalogDbContext>(CatalogDbContext.Configure)).Should().BeEquivalentTo(
            [.. new[]
            {
                "Content", "ContentVersion", "ContentVersionExperience", "ContentVersionTag", "ContentVersionPerson", "ContentVersionSource",
                "ContentVersionFollowUp", "ContentVersionReference", "ContentVersionMedia", "Course", "CourseVersion", "CourseVersionExperience",
                "CourseVersionTag", "CourseModule", "Lesson", "Tag", "Person", "Term", "Experience", "Language", "WorkflowLog",
            }.Select(name => read + name), "Materials.Infrastructure.Outbox.OutboxMessage"]);

        const string domain = "Materials.Domain.";
        EntityNames(Model<CatalogWriteDbContext>(CatalogWriteDbContext.Configure)).Should().BeEquivalentTo(
            [.. new[]
            {
                "Contents.Content", "ContentVersions.ContentVersion", "ContentVersions.VersionExperience", "ContentVersions.VersionTag", "ContentVersions.VersionPerson",
                "ContentVersions.VersionSource", "ContentVersions.VersionFollowUp", "ContentVersions.VersionReference", "ContentVersions.VersionMedia",
                "Courses.Course", "CourseVersions.CourseVersion", "CourseVersions.CourseExperience", "CourseVersions.CourseTag", "CourseVersions.CourseModule", "CourseVersions.Lesson",
                "Tags.Tag", "Persons.Person", "Terms.Term", "Experiences.Experience", "Languages.Language",
            }.Select(name => domain + name), read + "WorkflowLog", "Materials.Infrastructure.Outbox.OutboxMessage"]);

        const string activity = "Materials.Infrastructure.Persistence.Library.ReadModel.";
        EntityNames(Model<ActivityDbContext>(ActivityDbContext.Configure)).Should().BeEquivalentTo(
            [.. new[]
            {
                "Favorite", "UserContentState", "UserContentPosition", "Enrollment", "BlockState", "ContentRating", "ProcessedClientEvent",
                "UserQuizCompletion",
            }.Select(name => activity + name), "Materials.Infrastructure.Outbox.OutboxMessage"]);

        const string activityDomain = "Materials.Domain.Library.";
        EntityNames(Model<ActivityWriteDbContext>(ActivityWriteDbContext.Configure)).Should().BeEquivalentTo(
            [.. new[]
            {
                "ClientEvents.ProcessedClientEvent", "Favorites.Favorite", "Ratings.ContentRating", "Checklists.ChecklistState",
                "Quizzes.QuizCompletion", "Enrollments.Enrollment",
            }.Select(name => activityDomain + name), activity + "UserContentState", activity + "UserContentPosition",
            "Materials.Infrastructure.Outbox.OutboxMessage"]);
    }

    [Fact]
    public void The_catalog_write_model_maps_existing_tables_column_for_column_with_the_same_types()
    {
        var schema = Model<CatalogDbContext>(CatalogDbContext.Configure).GetRelationalModel();
        var write = Model<CatalogWriteDbContext>(CatalogWriteDbContext.Configure).GetRelationalModel();

        string.Join(Environment.NewLine, ColumnProblems(schema, write)).Should().BeEmpty();
        write.Tables.Should().NotBeEmpty();
    }

    [Fact]
    public void The_catalog_write_model_has_the_unique_indexes_and_foreign_keys_of_the_schema()
    {
        var schema = Model<CatalogDbContext>(CatalogDbContext.Configure).GetRelationalModel();
        var write = Model<CatalogWriteDbContext>(CatalogWriteDbContext.Configure).GetRelationalModel();

        string.Join(Environment.NewLine, KeyProblems(schema, write)).Should().BeEmpty();
    }

    [Fact]
    public void The_activity_write_model_maps_existing_tables_column_for_column_with_the_same_types()
    {
        var schema = Model<ActivityDbContext>(ActivityDbContext.Configure).GetRelationalModel();
        var write = Model<ActivityWriteDbContext>(ActivityWriteDbContext.Configure).GetRelationalModel();

        string.Join(Environment.NewLine, ColumnProblems(schema, write)).Should().BeEmpty();
        write.Tables.Should().HaveCount(schema.Tables.Count(), "model zapisu Aktywności obejmuje wszystkie tabele schematu");
    }

    [Fact]
    public void The_activity_write_model_has_the_unique_indexes_and_foreign_keys_of_the_schema()
    {
        var schema = Model<ActivityDbContext>(ActivityDbContext.Configure).GetRelationalModel();
        var write = Model<ActivityWriteDbContext>(ActivityWriteDbContext.Configure).GetRelationalModel();

        string.Join(Environment.NewLine, KeyProblems(schema, write)).Should().BeEmpty();
    }

    /// <summary>Tabele i kolumny modelu zapisu wobec schematu, w obie strony (typ, nullowalność, konwerter, domyślne, collation).</summary>
    private static List<string> ColumnProblems(IRelationalModel schema, IRelationalModel write)
    {
        var problems = new List<string>();

        foreach (var table in write.Tables)
        {
            var owner = schema.FindTable(table.Name, table.Schema);
            if (owner is null)
            {
                problems.Add($"tabela {table.Schema}.{table.Name} nie istnieje w schemacie");
                continue;
            }

            foreach (var column in table.Columns)
            {
                var expected = owner.FindColumn(column.Name);
                if (expected is null)
                {
                    problems.Add($"{table.Name}.{column.Name}: brak kolumny w schemacie");
                    continue;
                }

                if (Describe(expected) != Describe(column))
                    problems.Add($"{table.Name}.{column.Name}: {Describe(column)}, w schemacie {Describe(expected)}");
            }

            foreach (var column in owner.Columns.Where(c => table.FindColumn(c.Name) is null))
                problems.Add($"{table.Name}.{column.Name}: kolumna schematu nie jest zmapowana w modelu zapisu");
        }

        return problems;
    }

    /// <summary>Indeksy unikalne (z filtrami) i klucze obce modelu zapisu wobec schematu, w obie strony.</summary>
    private static List<string> KeyProblems(IRelationalModel schema, IRelationalModel write)
    {
        var problems = new List<string>();

        foreach (var table in write.Tables)
        {
            var owner = schema.FindTable(table.Name, table.Schema);
            if (owner is null)
                continue;

            // Indeksy unikalne rozstrzygają wyścigi zapisów (także filtrowany „jedna opublikowana wersja na język”): ten sam zestaw.
            var uniqueInWrite = table.Indexes.Where(i => i.IsUnique).Select(Describe).Order(StringComparer.Ordinal).ToList();
            var uniqueInSchema = owner.Indexes.Where(i => i.IsUnique).Select(Describe).Order(StringComparer.Ordinal).ToList();
            if (!uniqueInWrite.SequenceEqual(uniqueInSchema))
                problems.Add($"{table.Name}: indeksy unikalne [{string.Join("; ", uniqueInWrite)}], w schemacie [{string.Join("; ", uniqueInSchema)}]");

            // Klucze obce modelu zapisu (agregat i jego dzieci) są kluczami schematu z tym samym zachowaniem przy usuwaniu.
            foreach (var key in table.ForeignKeyConstraints)
            {
                var match = owner.ForeignKeyConstraints.FirstOrDefault(k => k.Name == key.Name);
                if (match is null || Describe(match) != Describe(key))
                    problems.Add($"{table.Name}: klucz obcy {Describe(key)}, w schemacie {(match is null ? "brak" : Describe(match))}");
            }

            // I odwrotnie: każdy klucz obcy schematu na zmapowanej tabeli jest w modelu zapisu.
            foreach (var key in owner.ForeignKeyConstraints.Where(k => table.ForeignKeyConstraints.All(w => w.Name != k.Name)))
                problems.Add($"{table.Name}: klucz obcy schematu {Describe(key)} nie jest zmapowany w modelu zapisu");
        }

        return problems;
    }

    [Fact]
    public void The_catalog_write_context_takes_only_the_connection_and_interceptors_of_the_catalog_database()
    {
        var interceptor = new NoopInterceptor();
        var catalog = new DbContextOptionsBuilder<CatalogDbContext>();
        CatalogDbContext.Configure(catalog, FakeConnection);
        catalog.AddInterceptors(interceptor);
        using (var read = new CatalogDbContext(catalog.Options))
        {
            // Model kontekstu odczytu podany wprost (np. skompilowany) nie może trafić do modelu zapisu.
            catalog.UseModel(read.GetService<IDesignTimeModel>().Model);
        }

        var write = new DbContextOptionsBuilder<CatalogWriteDbContext>();
        CatalogWriteDbContext.ConfigureFrom(write, catalog.Options);

        var core = write.Options.FindExtension<CoreOptionsExtension>()!;
        core.Interceptors.Should().ContainSingle().Which.Should().BeSameAs(interceptor);
        core.Model.Should().BeNull();
        Microsoft.EntityFrameworkCore.Infrastructure.RelationalOptionsExtension.Extract(write.Options).ConnectionString.Should().Be(FakeConnection);
        using var db = new CatalogWriteDbContext(write.Options);
        db.Model.FindEntityType(typeof(Materials.Domain.Contents.Content)).Should().NotBeNull();
    }

    [Fact]
    public void The_activity_write_context_takes_only_the_connection_and_interceptors_of_the_activity_database()
    {
        var interceptor = new NoopInterceptor();
        var activity = new DbContextOptionsBuilder<ActivityDbContext>();
        ActivityDbContext.Configure(activity, FakeConnection);
        activity.AddInterceptors(interceptor);
        using (var read = new ActivityDbContext(activity.Options))
        {
            activity.UseModel(read.GetService<IDesignTimeModel>().Model);
        }

        var write = new DbContextOptionsBuilder<ActivityWriteDbContext>();
        ActivityWriteDbContext.ConfigureFrom(write, activity.Options);

        var core = write.Options.FindExtension<CoreOptionsExtension>()!;
        core.Interceptors.Should().ContainSingle().Which.Should().BeSameAs(interceptor);
        core.Model.Should().BeNull();
        Microsoft.EntityFrameworkCore.Infrastructure.RelationalOptionsExtension.Extract(write.Options).ConnectionString.Should().Be(FakeConnection);
        using var db = new ActivityWriteDbContext(write.Options);
        db.Model.FindEntityType(typeof(Materials.Domain.Library.Enrollments.Enrollment)).Should().NotBeNull();
    }

    private static string Describe(IColumn column)
        => $"{column.StoreType} {(column.IsNullable ? "null" : "not null")} provider {column.ProviderClrType.Name}"
           + $" default {column.DefaultValue ?? column.DefaultValueSql ?? "-"} collation {column.Collation ?? "-"}"
           + (column.IsRowVersion ? " rowversion" : string.Empty);

    private static string Describe(ITableIndex index)
        => $"{index.Name} ({string.Join(", ", index.Columns.Select(c => c.Name))}){(index.Filter is { } filter ? " WHERE " + filter : string.Empty)}";

    private static string Describe(IForeignKeyConstraint key)
        => $"{key.Name} ({string.Join(", ", key.Columns.Select(c => c.Name))}) -> {key.PrincipalTable.Name} "
           + $"({string.Join(", ", key.PrincipalColumns.Select(c => c.Name))}) on delete {key.OnDeleteAction}";

    private static IEnumerable<string> EntityNames(IModel model) => model.GetEntityTypes().Select(e => e.ClrType.FullName!);

    private static IModel Model<T>(Action<DbContextOptionsBuilder, string> configure)
        where T : DbContext
    {
        var builder = new DbContextOptionsBuilder<T>();
        configure(builder, FakeConnection);
        using var db = (T)Activator.CreateInstance(typeof(T), builder.Options)!;
        return db.GetService<IDesignTimeModel>().Model;
    }

    private sealed class NoopInterceptor : IInterceptor;
}
