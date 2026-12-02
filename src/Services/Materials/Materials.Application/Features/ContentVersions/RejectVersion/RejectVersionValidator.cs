using FluentValidation;
using Materials.Application.Validation;

namespace Materials.Application.Features.ContentVersions.RejectVersion;

internal sealed class RejectVersionValidator : AbstractValidator<RejectVersion>
{
    public RejectVersionValidator() => RuleFor(c => c.Comment).WorkflowComment();
}
