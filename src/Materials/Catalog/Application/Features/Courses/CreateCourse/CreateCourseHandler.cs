using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Domain.CourseVersions;
using Materials.Shared.Application;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Courses;

internal sealed class CreateCourseHandler(
    ICourseRepository courses, ICatalogUnitOfWork unitOfWork, IPersistenceErrors persistence, TimeProvider clock)
    : IRequestHandler<CreateCourse, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCourse request, CancellationToken ct)
    {
        var created = Slug.Create(request.Slug);
        if (!created.IsSuccess)
        {
            return created.Failure!;
        }

        var slug = created.Value;

        // Slug jest unikalny także wśród kursów usuniętych (indeks unikalny obejmuje wszystkie wiersze).
        if (await courses.SlugExistsAsync(slug, ct))
        {
            return Course.SlugTaken(slug);
        }

        var course = Course.Create(slug, clock.GetUtcNow());
        courses.Add(course);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception exception) when (persistence.IsUniqueViolation(exception, CatalogUniqueRules.CourseSlug))
        {
            return Course.SlugTaken(slug);
        }

        return course.Id.Value;
    }
}
