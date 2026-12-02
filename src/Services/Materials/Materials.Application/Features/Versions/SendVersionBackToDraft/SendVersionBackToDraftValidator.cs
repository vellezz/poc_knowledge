using FluentValidation;
using Materials.Application.Validation;

namespace Materials.Application.Features.Versions;

internal sealed class SendVersionBackToDraftValidator : AbstractValidator<SendVersionBackToDraft>
{
    public SendVersionBackToDraftValidator() => RuleFor(c => c.Comment).WorkflowComment();
}
