using FluentValidation;
using Materials.Application.Validation;

namespace Materials.Application.Features.ContentVersions.RejectVersion;

internal sealed class RejectVersionValidator : AbstractValidator<RejectVersionCommand>
{
    public RejectVersionValidator() => RuleFor(c => c.Comment).WorkflowComment();
}
