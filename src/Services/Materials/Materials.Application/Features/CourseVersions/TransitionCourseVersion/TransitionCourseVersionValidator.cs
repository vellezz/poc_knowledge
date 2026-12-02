using FluentValidation;
using Materials.Application.Common;
using Materials.Application.Validation;
using Materials.Domain.Common;

namespace Materials.Application.Features.CourseVersions.TransitionCourseVersion;

internal sealed class TransitionCourseVersionValidator : AbstractValidator<TransitionCourseVersionCommand>
{
    public TransitionCourseVersionValidator()
    {
        RuleFor(c => c.To).Must(to => EnumText.TryParse<VersionState>(to, out _))
            .WithErrorCode(CatalogErrors.InvalidValue).WithMessage("Stan docelowy to draft, in_review, approved, published albo withdrawn.");
        RuleFor(c => c.Comment).WorkflowComment();
    }
}
