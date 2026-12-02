using FluentValidation;
using Materials.Application.Validation;

namespace Materials.Application.Features.ContentVersions.PublishVersion;

internal sealed class PublishVersionValidator : AbstractValidator<PublishVersionCommand>
{
    public PublishVersionValidator() => RuleFor(c => c.Comment).WorkflowComment();
}
