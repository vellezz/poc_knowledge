using FluentValidation;
using Materials.Application.Validation;

namespace Materials.Application.Features.ContentVersions.SendVersionBackToDraft;

internal sealed class SendVersionBackToDraftValidator : AbstractValidator<SendVersionBackToDraftCommand>
{
    public SendVersionBackToDraftValidator() => RuleFor(c => c.Comment).WorkflowComment();
}
