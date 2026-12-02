using Materials.Domain.CourseVersions;

namespace Materials.IntegrationTests.Catalog;

internal sealed class StoredCourseModule(CourseModule module)
{
    public Guid Id => module.Id.Value;
    public int Order => module.Order;
    public string Title => module.Title;
    public List<(Guid Id, int Order, Guid ContentId)> Lessons => [.. module.Lessons.Select(l => (l.Id.Value, l.Order, l.ContentId.Value))];
}
