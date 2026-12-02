using FluentValidation;
using Materials.Application.Validation;

namespace Materials.Application.Features.Versions;

internal sealed class RejectVersionValidator : AbstractValidator<RejectVersion>
{
    public RejectVersionValidator() => RuleFor(c => c.Comment).WorkflowComment();
}
