using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Courses;
using MediatR;

namespace Materials.Application.Features.Courses.CreateCourse;

internal sealed class CreateCourseHandler(ICourseRepository courses, TimeProvider clock) : IRequestHandler<CreateCourseCommand, Result<Guid>>
{
    public Task<Result<Guid>> Handle(CreateCourseCommand command, CancellationToken cancellationToken)
    {
        var course = Course.Create(clock.GetUtcNow());
        courses.Add(course);
        return Task.FromResult<Result<Guid>>(course.Id.Value);
    }
}
