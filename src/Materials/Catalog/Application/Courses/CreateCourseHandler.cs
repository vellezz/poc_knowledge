using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Courses;
using Materials.Shared.Application;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Courses;

internal sealed class CreateCourseHandler(
    ICourseRepository courses, ICatalogUnitOfWork unitOfWork, IPersistenceErrors persistence, TimeProvider clock)
    : IRequestHandler<CreateCourse, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCourse request, CancellationToken ct)
    {
        var errors = new List<ValidationError>();
        if (!Slug.TryCreate(request.Slug, out var slug))
        {
            FieldRules.Code(errors, "slug", request.Slug, Slug.MaxLength);
            return Failure.Validation(errors);
        }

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
