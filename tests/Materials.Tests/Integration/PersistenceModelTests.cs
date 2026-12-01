using Materials.Activity.Infrastructure.Persistence;
using Materials.Catalog.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Materials.Tests.Integration;

/// <summary>
/// Modele EF kontekstów bez połączenia z bazą: zbiór encji każdego kontekstu (konfiguracja w złym folderze nie może po cichu
/// dołączyć do kontekstu ani z niego wypaść) oraz zgodność modelu zapisu katalogu ze schematem, którego właścicielem jest
/// <see cref="CatalogDbContext"/> (te same tabele, kolumny, typy, nullowalność i nazwy indeksów unikalnych).
/// </summary>
public class PersistenceModelTests
{
    private const string FakeConnection = "Server=localhost;Database=model-test;Trusted_Connection=True;TrustServerCertificate=True";

    [Fact]
    public void Each_context_maps_exactly_its_entity_set()
    {
        EntityNames(Model<CatalogDbContext>(CatalogDbContext.Configure)).Should().BeEquivalentTo(
            "Content", "ContentVersion", "ContentVersionExperience", "ContentVersionTag", "ContentVersionPerson", "ContentVersionSource",
            "ContentVersionFollowUp", "ContentVersionReference", "ContentVersionMedia", "Course", "CourseVersion", "CourseVersionExperience",
            "CourseVersionTag", "CourseModule", "Lesson", "Tag", "Person", "Term", "Experience", "Language", "WorkflowLog", "OutboxMessage");

        EntityNames(Model<CatalogWriteDbContext>(CatalogWriteDbContext.Configure)).Should().BeEquivalentTo(
            "Contents.Content", "Contents.ContentVersion", "Contents.VersionExperience", "Contents.VersionTag", "Contents.VersionPerson",
            "Contents.VersionSource", "Contents.VersionFollowUp", "Contents.VersionReference", "Contents.VersionMedia",
            "Courses.Course", "Courses.CourseVersion", "Courses.CourseExperience", "Courses.CourseTag", "Courses.CourseModule", "Courses.Lesson",
            "Tags.Tag", "Persons.Person", "Terms.Term", "Experiences.Experience", "Languages.Language", "WorkflowLog", "OutboxMessage");

        EntityNames(Model<ActivityDbContext>(ActivityDbContext.Configure)).Should().BeEquivalentTo(
            "Favorite", "UserContentState", "UserContentPosition", "Enrollment", "BlockState", "ContentRating", "ProcessedClientEvent",
            "UserQuizCompletion", "OutboxMessage");
    }

    [Fact]
    public void The_catalog_write_model_maps_only_existing_tables_and_columns_with_the_same_types()
    {
        var schema = Model<CatalogDbContext>(CatalogDbContext.Configure).GetRelationalModel();
        var write = Model<CatalogWriteDbContext>(CatalogWriteDbContext.Configure).GetRelationalModel();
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
                    problems.Add($"{table.Name}.{column.Name}: brak kolumny w schemacie");
                else if (expected.StoreType != column.StoreType || expected.IsNullable != column.IsNullable)
                    problems.Add($"{table.Name}.{column.Name}: {column.StoreType} {(column.IsNullable ? "null" : "not null")}, "
                                 + $"w schemacie {expected.StoreType} {(expected.IsNullable ? "null" : "not null")}");
            }

            foreach (var index in table.Indexes.Where(i => i.IsUnique))
            {
                var columns = index.Columns.Select(c => c.Name).ToList();
                var match = owner.Indexes.FirstOrDefault(i => i.Name == index.Name);
                if (match is null || !match.IsUnique || !match.Columns.Select(c => c.Name).SequenceEqual(columns))
                    problems.Add($"{table.Name}: indeks {index.Name} ({string.Join(", ", columns)}) nie odpowiada schematowi");
            }
        }

        problems.Should().BeEmpty();
        write.Tables.Should().NotBeEmpty();
    }

    private static IEnumerable<string> EntityNames(IModel model)
        => model.GetEntityTypes().Select(e => e.ClrType.Namespace!.StartsWith("Materials.Catalog.Domain.", StringComparison.Ordinal)
                                               && e.ClrType.Namespace != "Materials.Catalog.Infrastructure.Persistence.ReadModel"
            ? e.ClrType.Namespace["Materials.Catalog.Domain.".Length..] + "." + e.ClrType.Name
            : e.ClrType.Name);

    private static IModel Model<T>(Action<DbContextOptionsBuilder, string> configure)
        where T : DbContext
    {
        var builder = new DbContextOptionsBuilder<T>();
        configure(builder, FakeConnection);
        using var db = (T)Activator.CreateInstance(typeof(T), builder.Options)!;
        return db.GetService<IDesignTimeModel>().Model;
    }
}
