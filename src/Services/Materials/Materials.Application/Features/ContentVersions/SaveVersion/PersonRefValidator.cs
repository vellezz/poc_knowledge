using FluentValidation;
using Materials.Application.Common;
using Materials.Domain.Common;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

internal sealed class PersonRefValidator : AbstractValidator<PersonRef>
{
    public PersonRefValidator()
    {
        RuleFor(p => p.PersonCode).Must(code => !string.IsNullOrWhiteSpace(code))
            .WithErrorCode(CatalogErrors.Required).WithMessage("Kod osoby jest wymagany.");
        RuleFor(p => p.Role).Must(role => EnumText.TryParse<PersonRole>(role, out _))
            .WithErrorCode(CatalogErrors.InvalidValue).WithMessage("Rola osoby to author albo reviewer.");
    }

    public static string? Key(PersonRef person)
        => !string.IsNullOrWhiteSpace(person.PersonCode) && EnumText.TryParse<PersonRole>(person.Role, out var role)
            ? $"{person.PersonCode.ToLowerInvariant()}|{role}"
            : null;
}
