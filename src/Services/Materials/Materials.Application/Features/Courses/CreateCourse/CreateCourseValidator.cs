using FluentValidation;
using Materials.Application.Validation;
using Materials.Domain.Common;

namespace Materials.Application.Features.Courses;

internal sealed class CreateCourseValidator : AbstractValidator<CreateCourse>
{
    public CreateCourseValidator() => RuleFor(c => c.Slug).WellFormedCode("slug", Slug.MaxLength);
}
