using Materials.Infrastructure.Persistence.Read;
using Materials.Infrastructure.Persistence.Write;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.IntegrationTests;

/// <summary>
/// Modele EF bez połączenia z bazą: zbiór encji modelu zapisu i modelu odczytu (konfiguracja w złym folderze nie może po
/// cichu dołączyć do kontekstu ani z niego wypaść).
/// </summary>
public class PersistenceModelTests
{
    private const string FakeConnection = "Server=localhost;Database=model-test;Trusted_Connection=True;TrustServerCertificate=True";

    [Fact]
    public void Each_context_maps_exactly_its_entity_set()
    {
        const string domain = "Materials.Domain.";
        const string records = "Materials.Infrastructure.Persistence.Write.Records.";
        var write = new DbContextOptionsBuilder<MaterialsWriteDbContext>();
        MaterialsWriteDbContext.Configure(write, FakeConnection);
        using (var db = new MaterialsWriteDbContext(write.Options, new Materials.Infrastructure.Events.DomainEventDispatcher(new ServiceCollection().BuildServiceProvider())))
        {
            EntityNames(db.GetService<IDesignTimeModel>().Model).Should().BeEquivalentTo(
            [
                .. new[]
                {
                    "Contents.Content", "ContentVersions.ContentVersion", "ContentVersions.VersionExperience", "ContentVersions.VersionTag",
                    "ContentVersions.VersionPerson", "ContentVersions.VersionSource", "ContentVersions.VersionFollowUp",
                    "ContentVersions.VersionReference", "ContentVersions.VersionMedia", "Courses.Course", "CourseVersions.CourseVersion",
                    "CourseVersions.CourseExperience", "CourseVersions.CourseTag", "CourseVersions.CourseModule", "CourseVersions.Lesson",
                    "Tags.Tag", "Persons.Person", "Terms.Term", "Experiences.Experience", "Languages.Language",
                    "Library.ClientEvents.ProcessedClientEvent", "Library.Favorites.Favorite", "Library.Ratings.ContentRating",
                    "Library.Checklists.ChecklistState", "Library.Quizzes.QuizCompletion", "Library.Enrollments.Enrollment",
                }.Select(name => domain + name),
                records + "WorkflowLog", records + "UserContentState", records + "UserContentPosition",
                "MassTransit.EntityFrameworkCoreIntegration.InboxState", "MassTransit.EntityFrameworkCoreIntegration.OutboxMessage",
                "MassTransit.EntityFrameworkCoreIntegration.OutboxState",
            ]);
        }

        const string rows = "Materials.Infrastructure.Persistence.Read.Models.";
        var read = new DbContextOptionsBuilder<MaterialsReadDbContext>();
        MaterialsReadDbContext.Configure(read, FakeConnection);
        using (var db = new MaterialsReadDbContext(read.Options))
        {
            EntityNames(db.GetService<IDesignTimeModel>().Model).Should().BeEquivalentTo(
            [
                .. new[]
                {
                    "Content", "ContentVersion", "ContentVersionExperience", "ContentVersionTag", "ContentVersionPerson", "ContentVersionSource",
                    "ContentVersionFollowUp", "ContentVersionReference", "ContentVersionMedia", "Course", "CourseVersion", "CourseVersionExperience",
                    "CourseVersionTag", "CourseModule", "Lesson", "Tag", "Person", "Term", "Experience", "Language", "WorkflowLog",
                    "Favorite", "UserContentState", "UserContentPosition", "Enrollment", "BlockState", "ContentRating", "ProcessedClientEvent",
                    "UserQuizCompletion",
                }.Select(name => rows + name + "Row"),
            ]);
        }
    }

    private static IEnumerable<string> EntityNames(IModel model) => model.GetEntityTypes().Select(e => e.ClrType.FullName!);
}
