using FluentValidation;
using Materials.Application.Common;
using Materials.Application.Validation;
using Materials.Domain.Common;

namespace Materials.Application.Features.Contents.CreateContent;

internal sealed class CreateContentValidator : AbstractValidator<CreateContentCommand>
{
    public CreateContentValidator()
    {
        RuleFor(c => c.Slug).WellFormedCode("slug", Slug.MaxLength);
        RuleFor(c => c.Type).Must(type => EnumText.TryParse<ContentType>(type, out _))
            .WithErrorCode(CatalogErrors.InvalidValue).WithMessage("Typ to article, lesson, audio albo video.");
    }
}
