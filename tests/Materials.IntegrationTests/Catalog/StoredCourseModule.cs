using Materials.Infrastructure.Persistence.Read.Models;

namespace Materials.IntegrationTests.Catalog;

internal sealed class StoredCourseModule(CourseModuleRow module, List<LessonRow> lessons)
{
    public Guid Id => module.Id;
    public int Order => module.Order;
    public string Title => module.Title;
    public List<LessonRow> Lessons => lessons;
}
