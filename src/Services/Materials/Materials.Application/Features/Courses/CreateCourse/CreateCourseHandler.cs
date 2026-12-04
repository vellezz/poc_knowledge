using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Courses;
using MediatR;

namespace Materials.Application.Features.Courses.CreateCourse;

internal sealed class CreateCourseHandler(ICourseRepository courses, TimeProvider clock) : IRequestHandler<CreateCourseCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCourseCommand command, CancellationToken cancellationToken)
    {
        if (!Slug.Create(command.Slug).TryGetValue(out var slug, out var invalid)) return invalid;
        if (await courses.SlugExistsAsync(slug, cancellationToken)) return CourseErrors.SlugTaken(slug);
        var course = Course.Create(slug, clock.GetUtcNow());
        courses.Add(course);
        return course.Id.Value;
    }
}
