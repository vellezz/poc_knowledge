using FluentValidation;
using Materials.Application.Validation;

namespace Materials.Application.Features.Versions;

internal sealed class PublishVersionValidator : AbstractValidator<PublishVersion>
{
    public PublishVersionValidator() => RuleFor(c => c.Comment).WorkflowComment();
}
