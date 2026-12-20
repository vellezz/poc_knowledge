using Materials.Domain.Common;
using Materials.Domain.Courses;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeCourseRepository : ICourseRepository
{
    public List<Course> Items { get; } = [];

    public Task<Course?> GetAsync(CourseId id, CancellationToken ct) => Task.FromResult(Items.SingleOrDefault(c => c.Id == id && !c.IsDeleted));

    public Task<Course?> GetDeletedAsync(CourseId id, CancellationToken ct) => Task.FromResult(Items.SingleOrDefault(c => c.Id == id && c.IsDeleted));

    public void Add(Course course) => Items.Add(course);
}
