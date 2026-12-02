using FluentValidation;
using Materials.Application.Validation;
using Materials.Domain.Common;

namespace Materials.Application.Features.Courses.CreateCourse;

internal sealed class CreateCourseValidator : AbstractValidator<CreateCourseCommand>
{
    public CreateCourseValidator() => RuleFor(c => c.Slug).WellFormedCode("slug", Slug.MaxLength);
}
