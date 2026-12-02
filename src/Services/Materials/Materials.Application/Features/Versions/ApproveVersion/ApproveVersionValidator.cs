using FluentValidation;
using Materials.Application.Validation;

namespace Materials.Application.Features.Versions;

internal sealed class ApproveVersionValidator : AbstractValidator<ApproveVersion>
{
    public ApproveVersionValidator() => RuleFor(c => c.Comment).WorkflowComment();
}
