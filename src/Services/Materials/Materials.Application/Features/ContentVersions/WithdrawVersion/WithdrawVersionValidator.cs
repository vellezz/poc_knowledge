using FluentValidation;
using Materials.Application.Validation;

namespace Materials.Application.Features.ContentVersions.WithdrawVersion;

internal sealed class WithdrawVersionValidator : AbstractValidator<WithdrawVersion>
{
    public WithdrawVersionValidator() => RuleFor(c => c.Comment).WorkflowComment();
}
