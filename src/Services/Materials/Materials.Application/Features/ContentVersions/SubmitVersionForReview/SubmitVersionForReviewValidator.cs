using FluentValidation;
using Materials.Application.Validation;

namespace Materials.Application.Features.ContentVersions.SubmitVersionForReview;

internal sealed class SubmitVersionForReviewValidator : AbstractValidator<SubmitVersionForReviewCommand>
{
    public SubmitVersionForReviewValidator() => RuleFor(c => c.Comment).WorkflowComment();
}
