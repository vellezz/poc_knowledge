using Materials.Domain.Common;
using Materials.Domain.Courses;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeCourseRepository : ICourseRepository
{
    public List<Course> Items { get; } = [];

    public Task<Course?> GetAsync(CourseId id, CancellationToken ct) => Task.FromResult(Items.SingleOrDefault(c => c.Id == id && !c.IsDeleted));

    public Task<bool> SlugExistsAsync(Slug slug, CancellationToken ct) => Task.FromResult(Items.Any(c => c.Slug == slug));

    public void Add(Course course) => Items.Add(course);
}
