using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Time;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Courses;

namespace Materials.Application.Features.Courses.CreateCourse;

/// <summary>
/// Slug jest unikalny także wśród kursów usuniętych; wyścig dwóch utworzeń z tym samym slugiem rozstrzyga indeks unikalny,
/// a ponowione wykonanie przegranego widzi zajęty slug.
/// </summary>
internal sealed class CreateCourseHandler(ICourseRepository courses, IClock clock) : ICommandHandler<CreateCourse, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCourse command, CancellationToken cancellationToken)
    {
        var slug = Slug.FromTrusted(command.Slug!);
        if (await courses.SlugExistsAsync(slug, cancellationToken)) return CourseErrors.SlugTaken(slug);
        var course = Course.Create(slug, clock.UtcNow);
        courses.Add(course);
        return course.Id.Value;
    }
}
