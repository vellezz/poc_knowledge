using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Experiences;
using Materials.Catalog.Domain.Languages;
using Materials.Catalog.Domain.Persons;
using Materials.Catalog.Domain.Tags;
using Materials.Catalog.Domain.Terms;
using Materials.Shared.Domain;
using static Materials.Tests.Domain.Catalog.CatalogSamples;

namespace Materials.Tests.Domain.Catalog.Dictionaries;

public class DictionaryTests
{
    private static readonly DictionaryCode Sen = DictionaryCode.Create("sen").Value;

    [Fact]
    public void A_tag_is_created_renamed_and_refuses_deletion_while_a_live_content_uses_it()
    {
        var tag = Tag.Create(Sen, Pl, "Sen");
        tag.Rename("Sen i odpoczynek");

        (tag.Code, tag.Language, tag.Name).Should().Be((Sen, Pl, "Sen i odpoczynek"));
        tag.Id.Value.Version.Should().Be(7);
        tag.Delete(usedByLiveContent: false).IsSuccess.Should().BeTrue();
        var refused = tag.Delete(usedByLiveContent: true).Failure!;
        (refused.Kind, refused.Code, refused.Message).Should().Be((FailureKind.Conflict, "in_use", "Tag 'sen' (pl) jest przypisany do wersji materiału."));
    }

    [Fact]
    public void A_person_is_described_as_a_whole()
    {
        var photo = Guid.NewGuid();
        var person = Person.Create(Sen, Pl, "Anna", "dr", "Bio", photo);
        person.Describe("Anna Nowak", null, null, null);

        (person.Name, person.Title, person.Bio, person.PhotoMediaId).Should().Be(("Anna Nowak", (string?)null, (string?)null, (Guid?)null));
        person.Delete(usedByLiveContent: true).Failure!.Code.Should().Be("in_use");
    }

    [Fact]
    public void A_term_is_deleted_softly_and_comes_back_on_revision()
    {
        var term = Term.Create(Sen, Pl, "Sen", "Stan odpoczynku.", T0);

        term.Delete(usedByPublishedVersion: true, T0.AddMinutes(1)).Failure!.Code.Should().Be("in_use");
        term.IsDeleted.Should().BeFalse();
        term.UpdatedAt.Should().Be(T0);

        term.Delete(usedByPublishedVersion: false, T0.AddMinutes(2)).IsSuccess.Should().BeTrue();
        (term.IsDeleted, term.UpdatedAt).Should().Be((true, T0.AddMinutes(2)));

        term.Revise("Sen", "Nowa definicja.", T0.AddMinutes(3));
        (term.IsDeleted, term.Definition, term.UpdatedAt).Should().Be((false, "Nowa definicja.", T0.AddMinutes(3)));
    }

    [Fact]
    public void Experiences_and_languages_refuse_deletion_while_in_use()
    {
        var experience = Experience.Create(DictionaryCode.Create("fizjo").Value, "Fizjo");
        experience.Delete(usedByVersions: true).Failure!.Message.Should().Be("Experience 'fizjo' jest używane przez wersje materiałów lub kursów.");
        experience.Delete(usedByVersions: false).IsSuccess.Should().BeTrue();

        var language = Language.Create(LanguageCode.Create("de").Value, "Deutsch", Collation.Create("German_PhoneBook_100_CI_AI").Value);
        language.Delete(inUse: true).Failure!.Message.Should().Be("Język 'de' jest używany przez wersje lub słowniki.");
        language.Delete(inUse: false).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Names_are_checked_by_the_command_validation_so_a_bad_name_is_a_programming_error()
    {
        var blank = () => Tag.Create(Sen, Pl, " ");
        var tooLong = () => Tag.Create(Sen, Pl, new string('a', Tag.NameMaxLength + 1));

        blank.Should().Throw<ArgumentException>();
        tooLong.Should().Throw<ArgumentOutOfRangeException>();
    }
}
