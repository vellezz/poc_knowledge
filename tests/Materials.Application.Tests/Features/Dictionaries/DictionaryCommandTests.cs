using Materials.Application.Features.Experiences;
using Materials.Application.Features.Experiences.DeleteExperience;
using Materials.Application.Features.Experiences.UpsertExperience;
using Materials.Application.Features.Languages;
using Materials.Application.Features.Languages.DeleteLanguage;
using Materials.Application.Features.Languages.UpsertLanguage;
using Materials.Application.Features.Persons;
using Materials.Application.Features.Persons.DeletePerson;
using Materials.Application.Features.Persons.UpsertPerson;
using Materials.Application.Features.Tags;
using Materials.Application.Features.Tags.DeleteTag;
using Materials.Application.Features.Tags.UpsertTag;
using Materials.Application.Features.Terms;
using Materials.Application.Features.Terms.DeleteTerm;
using Materials.Application.Features.Terms.UpsertTerm;
using Materials.Application.Tests.Fakes;
using Materials.Domain.Codes;
using Materials.Domain.Experiences;
using Materials.Domain.Languages;
using Materials.Domain.Persons;
using Materials.Domain.Tags;
using Materials.Domain.Terms;

namespace Materials.Application.Tests.Features.Dictionaries;

/// <summary>Handlery słowników: utworzenie albo zmiana (upsert) i usunięcie z regułą „w użyciu” sprawdzaną odczytem repozytorium.</summary>
public class DictionaryCommandTests
{
    private static readonly DictionaryCode Sen = DictionaryCode.FromTrusted("sen");
    private static readonly LanguageCode Pl = LanguageCode.FromTrusted("pl");

    private readonly PipelineHarness _app = new PipelineHarness().WithScopes(MaterialsScopes.DictionariesWrite);

    [Fact]
    public async Task A_tag_is_created_then_renamed_and_an_unknown_language_is_422()
    {
        (await _app.SendAsync(new UpsertTag(DictParam("sen"), LangParam("pl"), new TagInput("Sen")))).Value.Created.Should().BeTrue();
        (await _app.SendAsync(new UpsertTag(DictParam("sen"), LangParam("pl"), new TagInput("Sen i noc")))).Value
            .Should().BeEquivalentTo(new { Created = false, Value = new TagDto("sen", "pl", "Sen i noc") });
        (await _app.SendAsync(new UpsertTag(DictParam("sen"), LangParam("xx"), new TagInput("Sen")))).Failure!.Errors.Should().ContainSingle(e => e.Field == "language");
    }

    [Fact]
    public async Task A_tag_in_use_stays_and_an_unused_one_is_removed()
    {
        var tag = Tag.Create(Sen, Pl, "Sen");
        _app.Tags.Add(tag);
        _app.Tags.UsedByLiveContent.Add(tag);

        (await _app.SendAsync(new DeleteTag(DictParam("sen"), LangParam("pl")))).Failure!.Code.Should().Be("in_use");
        _app.Tags.UsedByLiveContent.Clear();
        (await _app.SendAsync(new DeleteTag(DictParam("sen"), LangParam("pl")))).IsSuccess.Should().BeTrue();
        _app.Tags.Items.Should().BeEmpty();
        (await _app.SendAsync(new DeleteTag(DictParam("sen"), LangParam("pl")))).Failure!.Code.Should().Be("not_found");
    }

    [Fact]
    public async Task A_person_is_created_then_described_with_a_photo_code()
    {
        var photo = Domain.Markup.ExternalId.Format(Guid.NewGuid());

        (await _app.SendAsync(new UpsertPerson(DictParam("anna"), LangParam("pl"), new PersonInput("Anna", null, null, null)))).Value.Created.Should().BeTrue();
        var described = await _app.SendAsync(new UpsertPerson(DictParam("anna"), LangParam("pl"), new PersonInput("Anna Nowak", "dr", "Bio", photo)));

        described.Value.Should().BeEquivalentTo(new { Created = false, Value = new PersonDto("anna", "pl", "Anna Nowak", "dr", "Bio", photo) });
    }

    [Fact]
    public async Task A_person_in_use_stays_and_an_unused_one_is_removed()
    {
        var person = Person.Create(Sen, Pl, "Anna", null, null, null);
        _app.Persons.Add(person);
        _app.Persons.UsedByLiveContent.Add(person);

        (await _app.SendAsync(new DeletePerson(DictParam("sen"), LangParam("pl")))).Failure!.Code.Should().Be("in_use");
        _app.Persons.UsedByLiveContent.Clear();
        (await _app.SendAsync(new DeletePerson(DictParam("sen"), LangParam("pl")))).IsSuccess.Should().BeTrue();
        _app.Persons.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task A_deleted_term_is_revived_by_an_upsert_and_counts_as_created()
    {
        var term = Term.Create(Sen, Pl, "Sen", "Stan.", FakeClock.T0);
        _app.Terms.Add(term);

        (await _app.SendAsync(new DeleteTerm(DictParam("sen"), LangParam("pl")))).IsSuccess.Should().BeTrue();
        term.IsDeleted.Should().BeTrue();
        var revived = await _app.SendAsync(new UpsertTerm(DictParam("sen"), LangParam("pl"), new TermInput("Sen", "Nowa definicja.")));

        revived.Value.Created.Should().BeTrue();
        (term.IsDeleted, term.Definition).Should().Be((false, "Nowa definicja."));
    }

    [Fact]
    public async Task A_term_used_by_a_published_version_stays()
    {
        var term = Term.Create(Sen, Pl, "Sen", "Stan.", FakeClock.T0);
        _app.Terms.Add(term);
        _app.Terms.UsedByPublishedVersion.Add(term);

        (await _app.SendAsync(new DeleteTerm(DictParam("sen"), LangParam("pl")))).Failure!.Code.Should().Be("in_use");
        term.IsDeleted.Should().BeFalse();
    }

    [Fact]
    public async Task An_experience_is_upserted_and_deleted_unless_used()
    {
        (await _app.SendAsync(new UpsertExperience(ExpParam("fizjo"), new ExperienceInput("Fizjo")))).Value.Created.Should().BeTrue();
        var experience = _app.Experiences.Items.Single();
        _app.Experiences.UsedByVersions.Add(experience);

        (await _app.SendAsync(new DeleteExperience(ExpParam("fizjo")))).Failure!.Code.Should().Be("in_use");
        _app.Experiences.UsedByVersions.Clear();
        (await _app.SendAsync(new DeleteExperience(ExpParam("fizjo")))).IsSuccess.Should().BeTrue();
        _app.Experiences.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task A_language_needs_a_collation_known_to_the_server_and_is_deleted_unless_used()
    {
        (await _app.SendAsync(new UpsertLanguage(LangParam("de"), new LanguageInput("Deutsch", "German_100_CI_AS")))).Failure!.Errors
            .Should().ContainSingle(e => e.Field == "collation" && e.Code == "unknown_collation");
        (await _app.SendAsync(new UpsertLanguage(LangParam("de"), new LanguageInput("Deutsch", "Polish_100_CI_AS")))).Value.Value
            .Should().Be(new LanguageDto("de", "Deutsch", "Polish_100_CI_AS"));
        var language = _app.Languages.Items.Single();
        _app.Languages.InUse.Add(language);

        (await _app.SendAsync(new DeleteLanguage(LangParam("de")))).Failure!.Code.Should().Be("in_use");
        _app.Languages.InUse.Clear();
        (await _app.SendAsync(new DeleteLanguage(LangParam("de")))).IsSuccess.Should().BeTrue();
        _app.Languages.Items.Should().BeEmpty();
    }
}
