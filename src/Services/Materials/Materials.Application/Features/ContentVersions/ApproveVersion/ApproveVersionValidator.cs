using FluentValidation;
using Materials.Application.Validation;

namespace Materials.Application.Features.ContentVersions.ApproveVersion;

internal sealed class ApproveVersionValidator : AbstractValidator<ApproveVersion>
{
    public ApproveVersionValidator() => RuleFor(c => c.Comment).WorkflowComment();
}
