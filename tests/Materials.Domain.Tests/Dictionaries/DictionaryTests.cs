using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Experiences;
using Materials.Domain.Languages;
using Materials.Domain.Persons;
using Materials.Domain.Tags;
using Materials.Domain.Terms;
using static Materials.Domain.Tests.CatalogSamples;

namespace Materials.Domain.Tests.Dictionaries;

public class DictionaryTests
{
    private static readonly DictionaryCode Sen = DictionaryCode.Create("sen").Ok();

    [Fact]
    public void A_tag_is_created_and_renamed_and_its_in_use_error_names_it()
    {
        var tag = Tag.Create(Sen, Pl, "Sen").Ok();
        tag.Rename("Sen i odpoczynek");

        (tag.Code, tag.Language, tag.Name).Should().Be((Sen, Pl, "Sen i odpoczynek"));
        tag.Id.Value.Version.Should().Be(7);
        var refused = TagErrors.InUse(tag.Code, tag.Language);
        (refused.Kind, refused.Code, refused.Message).Should().Be((FailureKind.Conflict, "in_use", "Tag 'sen' (pl) jest przypisany do wersji materiału."));
    }

    [Fact]
    public void A_person_is_described_as_a_whole()
    {
        var photo = Guid.NewGuid();
        var person = Person.Create(Sen, Pl, "Anna", "dr", "Bio", Domain.Markup.ExternalId.Format(photo)).Ok();
        person.PhotoMediaId.Should().Be(photo);
        person.Describe("Anna Nowak", null, null, null).IsSuccess.Should().BeTrue();

        (person.Name, person.Title, person.Bio, person.PhotoMediaId).Should().Be(("Anna Nowak", (string?)null, (string?)null, (Guid?)null));
        PersonErrors.InUse(person.Code, person.Language).Code.Should().Be("in_use");
    }

    [Fact]
    public void A_term_is_deleted_softly_and_comes_back_on_revision()
    {
        var term = Term.Create(Sen, Pl, "Sen", "Stan odpoczynku.", T0).Ok();

        term.Delete(usedByPublishedVersion: true, T0.AddMinutes(1)).Failure!.Code.Should().Be("in_use");
        term.IsDeleted.Should().BeFalse();
        term.UpdatedAt.Should().Be(T0);

        term.Delete(usedByPublishedVersion: false, T0.AddMinutes(2)).IsSuccess.Should().BeTrue();
        (term.IsDeleted, term.UpdatedAt).Should().Be((true, T0.AddMinutes(2)));

        term.Revise("Sen", "Nowa definicja.", T0.AddMinutes(3));
        (term.IsDeleted, term.Definition, term.UpdatedAt).Should().Be((false, "Nowa definicja.", T0.AddMinutes(3)));
    }

    [Fact]
    public void Experience_and_language_in_use_errors_name_them()
    {
        var experience = Experience.Create(ExperienceCode.Create("fizjo").Ok(), "Fizjo").Ok();
        ExperienceErrors.InUse(experience.Code).Message.Should().Be("Experience 'fizjo' jest używane przez wersje materiałów lub kursów.");

        var language = Language.Create(LanguageCode.Create("de").Ok(), "Deutsch", Collation.Create("German_PhoneBook_100_CI_AI").Ok()).Ok();
        LanguageErrors.InUse(language.Code).Message.Should().Be("Język 'de' jest używany przez wersje lub słowniki.");
    }

    [Fact]
    public void A_dictionary_entry_refuses_a_missing_or_too_long_text_and_stays_as_it_was()
    {
        static (string? Field, string Code)[] Errors(Result result) => [.. result.Failure!.Errors.Select(e => (e.Field, e.Code))];

        Errors(Tag.Create(Sen, Pl, " ")).Should().Equal(("name", "required"));
        Errors(Tag.Create(Sen, Pl, new string('a', Tag.NameMaxLength + 1))).Should().Equal(("name", "too_long"));
        Errors(Experience.Create(Exp("fizjo"), null)).Should().Equal(("name", "required"));
        Errors(Language.Create(Lang("de"), "", Collation.Create("German_PhoneBook_100_CI_AI").Ok())).Should().Equal(("name", "required"));
        Errors(Term.Create(Sen, Pl, "Sen", " ", T0)).Should().Equal(("definition", "required"));
        Errors(Person.Create(Sen, Pl, null, new string('t', Person.TitleMaxLength + 1), null, "zły"))
            .Should().Equal(("name", "required"), ("title", "too_long"), ("photoMediaCode", "invalid_code"));

        var tag = Tag.Create(Sen, Pl, "Sen").Ok();
        tag.Rename("").IsSuccess.Should().BeFalse();
        tag.Name.Should().Be("Sen");
    }
}
