using FluentValidation;
using Materials.Application.Validation;
using Materials.Domain.Codes;
using Materials.Domain.Persons;

namespace Materials.Application.Features.Persons.UpsertPerson;

internal sealed class UpsertPersonValidator : AbstractValidator<UpsertPersonCommand>
{
    public UpsertPersonValidator()
    {
        RuleFor(c => c.Code).WellFormedCode("code", DictionaryCode.MaxLength);
        RuleFor(c => c.Input.Name).RequiredText(Person.NameMaxLength).OverridePropertyName("name");
        RuleFor(c => c.Input.Title).MaxLengthText(Person.TitleMaxLength).OverridePropertyName("title");
        RuleFor(c => c.Input.PhotoMediaCode).ExternalCode().When(c => c.Input.PhotoMediaCode is not null).OverridePropertyName("photoMediaCode");
    }
}
