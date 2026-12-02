using FluentValidation;
using Materials.Application.Validation;

namespace Materials.Application.Features.Versions;

internal sealed class SubmitVersionForReviewValidator : AbstractValidator<SubmitVersionForReview>
{
    public SubmitVersionForReviewValidator() => RuleFor(c => c.Comment).WorkflowComment();
}
