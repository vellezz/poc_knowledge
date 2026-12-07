using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Materials.Application.Features.ContentVersions.SaveVersion;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.Markup;
using Materials.Domain.Tests.Markup;
using Materials.Infrastructure.Markup;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.IntegrationTests.Catalog.AdminApi;

namespace Materials.IntegrationTests.Catalog;

[Collection("app")]
public class SaveVersionTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _author = fixture.CreateClient(TestIdentity.Admin("author"));

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _author.Dispose();
        return ValueTask.CompletedTask;
    }

    private static readonly SourceItem Z1 = new("z1", "Walker M. Why We Sleep. 2017.", null, null);

    private async Task ArrangeSampleTargetsAsync()
    {
        await AddTermAsync(fixture, "melatonina");
        await AddContentAsync(fixture, "rytm-dobowy", id: Guid.Parse(SampleIds.RytmDobowy));
        await AddContentAsync(fixture, "drzemki", id: Guid.Parse(SampleIds.Drzemki));
    }

    [Fact]
    public async Task Saving_the_sample_stores_derived_body_media_and_references()
    {
        await ArrangeSampleTargetsAsync();
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);

        var response = await SaveAsync(_author, versionId, rowVersion, Command(Sample) with { Sources = [Z1] });

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        json.GetProperty("rowVersion").GetString().Should().NotBe(rowVersion);
        json.GetProperty("bodyMarkdown").GetString().Should().Be(Sample);
        json.GetProperty("isStale").GetBoolean().Should().BeFalse();

        var version = await LoadVersionAsync(fixture, versionId);
        version.BodyMarkdown.Should().Be(Sample);
        version.BodyFormatVersion.Should().Be(1);
        var read = await GetJsonAsync(_author, $"{Routes.Editorial.Versions}/{versionId}");
        read.GetProperty("bodyJson").GetString().Should().StartWith("{\"schemaVersion\":1,\"blocks\":[").And.Contain("\"type\":\"heading\"");
        read.GetProperty("bodyText").GetString().Should().Contain("Dorosły potrzebuje");
        read.GetProperty("bodySchemaVersion").GetInt32().Should().Be(1);
        version.Media.Select(m => m.MediaId).Should().BeEquivalentTo([
            SampleIds.FazySnuGuid, SampleIds.Oddech478Guid, SampleIds.RelaksacjaWieczornaGuid,
            SampleIds.Sypialnia1Guid, SampleIds.Sypialnia2Guid, SampleIds.DziennikSnuPdfGuid,
        ]);
        version.Sources.Should().ContainSingle(s => s.Code == "z1" && s.Order == 0);

        var references = version.References.Select(r => (r.Kind, r.ExternalId, r.Code, r.Placement, r.Role)).ToList();
        references.Should().Contain((ReferenceKind.Quiz, SampleIds.SenQuiz1Guid, null, ReferencePlacement.Body, ReferenceRole.Checks));
        references.Should().Contain((ReferenceKind.Content, Guid.Parse(SampleIds.Drzemki), null, ReferencePlacement.Body, null));
        references.Should().Contain((ReferenceKind.Content, Guid.Parse(SampleIds.RytmDobowy), null, ReferencePlacement.Body, null));
        references.Should().Contain((ReferenceKind.Term, null, "melatonina", ReferencePlacement.Body, null));
        references.Should().HaveCount(4, "cite nie trafia do spisu odwołań");
    }

    [Fact]
    public async Task Get_returns_every_field_with_external_ids_as_base62()
    {
        await ArrangeSampleTargetsAsync();
        await AddTagAsync(fixture, "sen");
        await AddPersonAsync(fixture, "anna");
        var (contentId, versionId, rowVersion) = await CreateDraftAsync(_author);
        var newRowVersion = await SaveOkAsync(_author, versionId, rowVersion, Command(Sample) with
        {
            Summary = "Krótko o śnie", DurationSec = 300, Level = "basic", AgeBand = "adult",
            ReviewDueAt = new DateOnly(2027, 6, 1), CompletionPercent = 80, CompletionMinSec = 60,
            MinAppVersion = "2.1.0", AllowOffline = true, OfflineSizeBytes = 1234,
            Experiences = ["mental"], Tags = ["sen"], Persons = [new PersonRef("anna", "author")], Sources = [Z1],
            FollowUps = [new FollowUpItem("exercise", SampleIds.Id1, "Zrób ćwiczenie", null, false)],
        });

        var json = await GetJsonAsync(_author, $"{Routes.Editorial.Versions}/{versionId}");

        json.GetProperty("id").GetGuid().Should().Be(versionId);
        json.GetProperty("contentId").GetGuid().Should().Be(contentId);
        json.GetProperty("language").GetString().Should().Be("pl");
        json.GetProperty("versionNo").GetInt32().Should().Be(1);
        json.GetProperty("state").GetString().Should().Be("draft");
        json.GetProperty("title").GetString().Should().Be("Sen");
        json.GetProperty("summary").GetString().Should().Be("Krótko o śnie");
        json.GetProperty("durationSec").GetInt32().Should().Be(300);
        json.GetProperty("level").GetString().Should().Be("basic");
        json.GetProperty("ageBand").GetString().Should().Be("adult");
        json.GetProperty("reviewDueAt").GetString().Should().Be("2027-06-01");
        json.GetProperty("completionPercent").GetInt32().Should().Be(80);
        json.GetProperty("completionMinSec").GetInt32().Should().Be(60);
        json.GetProperty("minAppVersion").GetString().Should().Be("2.1.0");
        json.GetProperty("allowOffline").GetBoolean().Should().BeTrue();
        json.GetProperty("offlineSizeBytes").GetInt64().Should().Be(1234);
        json.GetProperty("bodyMarkdown").GetString().Should().Be(Sample);
        json.GetProperty("rowVersion").GetString().Should().Be(newRowVersion);
        json.GetProperty("isStale").GetBoolean().Should().BeFalse();
        json.GetProperty("experiences").EnumerateArray().Select(e => e.GetString()).Should().Equal("mental");
        json.GetProperty("tags").EnumerateArray().Select(e => e.GetString()).Should().Equal("sen");
        json.GetProperty("persons")[0].GetProperty("personCode").GetString().Should().Be("anna");
        json.GetProperty("persons")[0].GetProperty("role").GetString().Should().Be("author");
        json.GetProperty("sources")[0].GetProperty("code").GetString().Should().Be("z1");
        json.GetProperty("followUps")[0].GetProperty("code").GetString().Should().Be(SampleIds.Id1);
        json.GetProperty("followUps")[0].GetProperty("kind").GetString().Should().Be("exercise");
        json.GetProperty("followUps")[0].GetProperty("role").GetString().Should().Be("suggests");
        json.GetProperty("mediaCodes").EnumerateArray().Select(e => e.GetString()).Should().BeEquivalentTo([
            SampleIds.FazySnu, SampleIds.Oddech478, SampleIds.RelaksacjaWieczorna,
            SampleIds.Sypialnia1, SampleIds.Sypialnia2, SampleIds.DziennikSnuPdf,
        ]);
        var references = json.GetProperty("references").EnumerateArray()
            .Select(r => (r.GetProperty("kind").GetString(), r.GetProperty("code").GetString(), r.GetProperty("placement").GetString()))
            .ToList();
        references.Should().Contain(("quiz", SampleIds.SenQuiz1, "body"));
        references.Should().Contain(("term", "melatonina", "body"));
        references.Should().Contain(("exercise", SampleIds.Id1, "follow_up"));
    }

    [Fact]
    public async Task Follow_ups_get_default_roles_and_the_reference_list_is_recomputed_on_every_save()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);
        var exercise = new FollowUpItem("exercise", SampleIds.Id1, "Zrób ćwiczenie", null, false);
        var quiz = new FollowUpItem("quiz", SampleIds.Id2, "Sprawdź się", null, false);

        rowVersion = await SaveOkAsync(_author, versionId, rowVersion, Command("Akapit.") with { FollowUps = [exercise, quiz] });

        var version = await LoadVersionAsync(fixture, versionId);
        version.References.Select(r => (r.Kind, r.ExternalId, r.Placement, r.Role, r.RequiredForCompletion)).Should().BeEquivalentTo([
            (ReferenceKind.Exercise, (Guid?)Guid.Parse("00000000-0000-0000-0000-000000000001"), ReferencePlacement.FollowUp, (ReferenceRole?)ReferenceRole.Suggests, false),
            (ReferenceKind.Quiz, (Guid?)Guid.Parse("00000000-0000-0000-0000-000000000002"), ReferencePlacement.FollowUp, (ReferenceRole?)ReferenceRole.Checks, false),
        ]);
        version.FollowUps.OrderBy(f => f.Order).Select(f => (f.Kind, f.Label, f.Role, f.Order)).Should().Equal(
            (ReferenceKind.Exercise, "Zrób ćwiczenie", ReferenceRole.Suggests, 0),
            (ReferenceKind.Quiz, "Sprawdź się", ReferenceRole.Checks, 1));

        await SaveOkAsync(_author, versionId, rowVersion, Command("Akapit.") with { FollowUps = [quiz] });

        version = await LoadVersionAsync(fixture, versionId);
        version.References.Should().ContainSingle().Which.Kind.Should().Be(ReferenceKind.Quiz);
        version.FollowUps.Should().ContainSingle().Which.Order.Should().Be(0);
    }

    [Fact]
    public async Task An_explicit_follow_up_role_is_kept()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);

        await SaveOkAsync(_author, versionId, rowVersion, Command("Akapit.") with
        {
            FollowUps = [new FollowUpItem("quiz", SampleIds.Id2, "Quiz", "suggests", false), new FollowUpItem("tool", SampleIds.Id3, "Narzędzie", "checks", false)],
        });

        var version = await LoadVersionAsync(fixture, versionId);
        version.References.Select(r => (r.Kind, r.Role)).Should().BeEquivalentTo([
            (ReferenceKind.Quiz, (ReferenceRole?)ReferenceRole.Suggests), (ReferenceKind.Tool, (ReferenceRole?)ReferenceRole.Checks),
        ]);
    }

    [Fact]
    public async Task Required_for_completion_is_allowed_only_for_quizzes()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);
        var before = await SnapshotAsync(fixture, versionId);

        var response = await SaveAsync(_author, versionId, rowVersion, Command("Akapit.") with
        {
            FollowUps = [new FollowUpItem("exercise", SampleIds.Id1, "Zrób ćwiczenie", null, true)],
        });

        await response.ShouldBeValidationErrorAsync("not_allowed", field: "followUps[0].requiredForCompletion");
        (await SnapshotAsync(fixture, versionId)).Should().Be(before);
    }

    [Fact]
    public async Task A_required_follow_up_quiz_marks_every_reference_to_that_quiz_as_required()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);
        var body = $":::embed{{#e1 kind=quiz code={SampleIds.SenQuiz1}}}\n:::\n";

        await SaveOkAsync(_author, versionId, rowVersion, Command(body) with
        {
            FollowUps = [new FollowUpItem("quiz", SampleIds.SenQuiz1, "Quiz", null, true), new FollowUpItem("quiz", SampleIds.Id2, "Inny quiz", null, false)],
        });

        var version = await LoadVersionAsync(fixture, versionId);
        version.References.Where(r => r.ExternalId == SampleIds.SenQuiz1Guid).Select(r => (r.Placement, r.RequiredForCompletion))
            .Should().BeEquivalentTo([(ReferencePlacement.Body, true), (ReferencePlacement.FollowUp, true)]);
        version.References.Single(r => r.ExternalId != SampleIds.SenQuiz1Guid).RequiredForCompletion.Should().BeFalse();
        version.FollowUps.Single(f => f.ExternalId == SampleIds.SenQuiz1Guid).RequiredForCompletion.Should().BeTrue();
    }

    [Fact]
    public async Task A_body_only_quiz_is_required_when_listed_in_required_quiz_codes()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);
        var body = $":::embed{{#e1 kind=quiz code={SampleIds.SenQuiz1}}}\n:::\n\n:::embed{{#e2 kind=quiz code={SampleIds.Id2}}}\n:::\n";

        await SaveOkAsync(_author, versionId, rowVersion, Command(body) with { RequiredQuizCodes = [SampleIds.SenQuiz1] });

        var version = await LoadVersionAsync(fixture, versionId);
        version.References.Select(r => (r.ExternalId, r.RequiredForCompletion)).Should().BeEquivalentTo([
            ((Guid?)SampleIds.SenQuiz1Guid, true), ((Guid?)Guid.Parse("00000000-0000-0000-0000-000000000002"), false),
        ]);
        var json = await GetJsonAsync(_author, $"{Routes.Editorial.Versions}/{versionId}");
        json.GetProperty("requiredQuizCodes").EnumerateArray().Select(e => e.GetString()).Should().Equal(SampleIds.SenQuiz1);
    }

    [Theory]
    [InlineData("0000000000000000000009", "unknown_required_quiz")] // poprawny id, ale tego quizu wersja nie wskazuje
    [InlineData("nie-base62", "invalid_code")]
    public async Task Required_quiz_codes_must_be_valid_and_name_a_quiz_of_this_version(string code, string error)
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);
        var before = await SnapshotAsync(fixture, versionId);

        var response = await SaveAsync(_author, versionId, rowVersion, Command($":::embed{{#e1 kind=exercise code={SampleIds.Id1}}}\n:::\n") with
        {
            RequiredQuizCodes = [code],
        });

        await response.ShouldBeValidationErrorAsync(error, field: "requiredQuizCodes[0]");
        (await SnapshotAsync(fixture, versionId)).Should().Be(before);
    }

    [Fact]
    public async Task Required_quiz_codes_cannot_name_a_non_quiz_reference()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);

        var response = await SaveAsync(_author, versionId, rowVersion, Command($":::embed{{#e1 kind=exercise code={SampleIds.Id1}}}\n:::\n") with
        {
            RequiredQuizCodes = [SampleIds.Id1],
        });

        await response.ShouldBeValidationErrorAsync("unknown_required_quiz", field: "requiredQuizCodes[0]");
    }

    [Theory]
    [InlineData("quiz", "nie-base62", "invalid_code", "followUps[0].code")]
    [InlineData("content", SampleIds.Id1, "invalid_value", "followUps[0].kind")]
    [InlineData("quiz", SampleIds.Id1, "invalid_value", "followUps[0].role")] // rola "maybe" ustawiana niżej
    public async Task Follow_up_fields_are_validated(string kind, string code, string error, string field)
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);
        var role = field.EndsWith(".role") ? "maybe" : null;
        var before = await SnapshotAsync(fixture, versionId);

        var response = await SaveAsync(_author, versionId, rowVersion, Command("Akapit.") with
        {
            FollowUps = [new FollowUpItem(kind, code, "Etykieta", role, false)],
        });

        await response.ShouldBeValidationErrorAsync(error, field: field);
        (await SnapshotAsync(fixture, versionId)).Should().Be(before);
    }

    [Fact]
    public async Task A_markup_syntax_error_is_reported_with_code_and_line_and_nothing_is_saved()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);
        var before = await SnapshotAsync(fixture, versionId);

        var response = await SaveAsync(_author, versionId, rowVersion, Command("Akapit.\n\n# Tytuł w treści\n"));

        var json = await response.ShouldBeValidationErrorAsync(MarkupErrorCodes.H1NotAllowed, line: 3);
        json.GetProperty("errors")[0].GetProperty("message").GetString().Should().NotBeNullOrEmpty();
        (await SnapshotAsync(fixture, versionId)).Should().Be(before);
    }

    [Theory]
    [InlineData("Wstęp.\n\nZobacz [pojęcie](term:nieznany).\n", "unknown_term", 3)]
    [InlineData("Wstęp.\n\nZobacz [pojęcie](term:angielski).\n", "unknown_term", 3)] // istnieje tylko w języku en
    [InlineData("Wstęp.\n\nZobacz [pojęcie](term:usuniety).\n", "unknown_term", 3)] // usunięte miękko
    [InlineData($"Zobacz [materiał](content:{SampleIds.ContentA}).\n", "unknown_content", 1)]
    [InlineData($"Zobacz [materiał](content:{SampleIds.ContentB}).\n", "unknown_content", 1)] // usunięty miękko
    [InlineData($"Wstęp.\n\n:::content{{#m1 code={SampleIds.ContentA}}}\n:::\n", "unknown_content", 3)]
    [InlineData("Wstęp.\n\n\nTak mówi [1](cite:x).\n", "unknown_source", 4)]
    public async Task Unknown_references_in_the_body_are_reported_with_line(string body, string error, int line)
    {
        await AddTermAsync(fixture, "angielski", language: "en");
        await AddTermAsync(fixture, "usuniety", deleted: true);
        await AddContentAsync(fixture, "usuniety", deleted: true, id: Guid.Parse(SampleIds.ContentB));
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);
        var before = await SnapshotAsync(fixture, versionId);

        var response = await SaveAsync(_author, versionId, rowVersion, Command(body) with { Sources = [Z1] });

        await response.ShouldBeValidationErrorAsync(error, line: line);
        (await SnapshotAsync(fixture, versionId)).Should().Be(before);
    }

    [Fact]
    public async Task Unknown_experience_tag_and_person_are_reported_by_field()
    {
        await AddTagAsync(fixture, "angielski", language: "en");
        await AddPersonAsync(fixture, "anna");
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);
        var before = await SnapshotAsync(fixture, versionId);

        var duplicated = await SaveAsync(_author, versionId, rowVersion, Command("Akapit.") with { Experiences = ["mental", "mental", "kosmos"] });
        await duplicated.ShouldBeValidationErrorAsync("duplicate_value", field: "experiences[1]");

        var response = await SaveAsync(_author, versionId, rowVersion, Command("Akapit.") with
        {
            Experiences = ["mental", "kosmos"], // indeks błędu to pozycja w komendzie
            Tags = ["angielski"],
            Persons = [new PersonRef("anna", "author"), new PersonRef("nikt", "reviewer")],
        });

        await response.ShouldBeValidationErrorAsync("unknown_experience", field: "experiences[1]");
        await response.ShouldBeValidationErrorAsync("unknown_tag", field: "tags[0]");
        await response.ShouldBeValidationErrorAsync("unknown_person", field: "persons[1].personCode");
        (await SnapshotAsync(fixture, versionId)).Should().Be(before);
    }

    [Fact]
    public async Task Duplicates_in_collections_are_rejected()
    {
        await AddTagAsync(fixture, "sen");
        await AddPersonAsync(fixture, "anna");
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);

        var response = await SaveAsync(_author, versionId, rowVersion, Command("Akapit.") with
        {
            Experiences = ["mental", "mental"],
            Tags = ["sen", "sen"],
            Persons = [new PersonRef("anna", "author"), new PersonRef("anna", "author"), new PersonRef("anna", "reviewer")],
            Sources = [Z1, Z1 with { Text = "Inny" }],
        });

        await response.ShouldBeValidationErrorAsync("duplicate_value", field: "experiences[1]");
        await response.ShouldBeValidationErrorAsync("duplicate_value", field: "tags[1]");
        await response.ShouldBeValidationErrorAsync("duplicate_value", field: "persons[1]");
        await response.ShouldBeValidationErrorAsync("duplicate_value", field: "sources[1].code");
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("errors").EnumerateArray();
        errors.Should().NotContain(e => e.GetProperty("field").GetString() == "persons[2]", "ta sama osoba w innej roli jest dozwolona");
    }

    [Fact]
    public async Task Persons_and_sources_keep_their_order_and_are_replaced_on_every_save()
    {
        await AddPersonAsync(fixture, "anna");
        await AddPersonAsync(fixture, "jan");
        await AddTagAsync(fixture, "sen");
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);
        var command = Command("Akapit [1](cite:b) i [2](cite:a).") with
        {
            Persons = [new PersonRef("jan", "author"), new PersonRef("anna", "author"), new PersonRef("anna", "reviewer")],
            Sources = [new SourceItem("b", "Źródło B", "https://example.org/b", null), new SourceItem("a", "Źródło A", null, "10.1000/a")],
            Experiences = ["mental"], Tags = ["sen"],
        };

        rowVersion = await SaveOkAsync(_author, versionId, rowVersion, command);
        await SaveOkAsync(_author, versionId, rowVersion, command);

        var version = await LoadVersionAsync(fixture, versionId);
        version.People.OrderBy(p => p.Order).Select(p => (p.Code.Value, p.Role)).Should().Equal(
            ("jan", PersonRole.Author), ("anna", PersonRole.Author), ("anna", PersonRole.Reviewer));
        version.Sources.OrderBy(s => s.Order).Select(s => (s.Code, s.Url, s.Doi)).Should().Equal(
            ("b", "https://example.org/b", null), ("a", null, "10.1000/a"));
    }

    [Fact]
    public async Task An_unregistered_media_id_with_valid_syntax_is_accepted()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);

        await SaveOkAsync(_author, versionId, rowVersion, Command($"![Opis](media:{SampleIds.Id4})"));

        var version = await LoadVersionAsync(fixture, versionId);
        version.Media.Should().ContainSingle().Which.MediaId.Should().Be(Guid.Parse("00000000-0000-0000-0000-000000000004"));
    }

    [Fact]
    public async Task A_media_code_that_is_not_base62_is_rejected_with_its_line()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);
        var before = await SnapshotAsync(fixture, versionId);

        var response = await SaveAsync(_author, versionId, rowVersion, Command("Wstęp.\n\n![Opis](media:nie-ma-takiego)\n"));

        await response.ShouldBeValidationErrorAsync(MarkupErrorCodes.InvalidCode, line: 3);
        (await SnapshotAsync(fixture, versionId)).Should().Be(before);
    }

    [Fact]
    public async Task Missing_ids_are_added_to_the_stored_and_returned_markdown()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);

        var response = await SaveAsync(_author, versionId, rowVersion, Command("## Nagłówek\n\nAkapit.\n"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        json.GetProperty("bodyMarkdown").GetString().Should().Be("## Nagłówek {#h1}\n\nAkapit.\n");
        (await LoadVersionAsync(fixture, versionId)).BodyMarkdown.Should().Be("## Nagłówek {#h1}\n\nAkapit.\n");
    }

    [Theory]
    [InlineData(0, null, "completionPercent")]
    [InlineData(101, null, "completionPercent")]
    [InlineData(null, -1, "completionMinSec")]
    public async Task Completion_threshold_out_of_range_is_rejected(int? percent, int? minSec, string field)
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);
        var before = await SnapshotAsync(fixture, versionId);

        var response = await SaveAsync(_author, versionId, rowVersion, Command("Akapit.") with { CompletionPercent = percent, CompletionMinSec = minSec });

        await response.ShouldBeValidationErrorAsync("out_of_range", field: field);
        (await SnapshotAsync(fixture, versionId)).Should().Be(before);
    }

    [Fact]
    public async Task Completion_threshold_bounds_are_accepted()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);

        rowVersion = await SaveOkAsync(_author, versionId, rowVersion, Command("Akapit.") with { CompletionPercent = 1, CompletionMinSec = 0 });
        await SaveOkAsync(_author, versionId, rowVersion, Command("Akapit.") with { CompletionPercent = 100 });
    }

    [Theory]
    [InlineData("", "required")]
    [InlineData("   ", "required")]
    public async Task Title_is_required(string title, string error)
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);

        var response = await SaveAsync(_author, versionId, rowVersion, Command("Akapit.", title));

        await response.ShouldBeValidationErrorAsync(error, field: "title");
    }

    [Fact]
    public async Task Title_longer_than_300_characters_is_rejected()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);

        var response = await SaveAsync(_author, versionId, rowVersion, Command("Akapit.", new string('a', 301)));

        await response.ShouldBeValidationErrorAsync("too_long", field: "title");
    }

    [Theory]
    [InlineData(2)]
    [InlineData(8)]
    public async Task Parallel_saves_with_the_same_if_match_let_exactly_one_win_without_mixing_payloads(int n)
    {
        await AddTagAsync(fixture, "wspolny");
        await AddPersonAsync(fixture, "wspolna");
        for (var i = 0; i < n; i++)
        {
            await AddTagAsync(fixture, $"t{i}");
            await AddPersonAsync(fixture, $"p{i}");
        }

        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);
        SaveVersionInput CommandFor(int i) => Command($"Treść {i}.") with
        {
            Experiences = ["mental"],
            Tags = ["wspolny", $"t{i}"],
            Persons = [new PersonRef("wspolna", "author"), new PersonRef($"p{i}", "author")],
            Sources = [new SourceItem("z1", $"Źródło {i}", null, null)],
        };

        var responses = await Task.WhenAll(Enumerable.Range(0, n).Select(i => SaveAsync(_author, versionId, rowVersion, CommandFor(i))));

        responses.Select(r => (int)r.StatusCode).Should().OnlyContain(s => s == 200 || s == 409, "żaden zapis nie może skończyć się 5xx");
        responses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1);
        foreach (var loser in responses.Where(r => r.StatusCode == HttpStatusCode.Conflict))
            await loser.ShouldBeProblemAsync(HttpStatusCode.Conflict, "concurrency_conflict");

        var winner = Array.FindIndex(responses, r => r.StatusCode == HttpStatusCode.OK);
        var returnedRowVersion = (await responses[winner].Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("rowVersion").GetString();
        var version = await LoadVersionAsync(fixture, versionId);
        version.BodyMarkdown.Should().Be($"Treść {winner}.");
        version.Tags.Select(t => t.Code.Value).Should().BeEquivalentTo(["wspolny", $"t{winner}"]);
        version.People.Select(p => p.Code.Value).Should().BeEquivalentTo(["wspolna", $"p{winner}"]);
        version.Sources.Should().ContainSingle().Which.Text.Should().Be($"Źródło {winner}");
        version.Experiences.Should().ContainSingle();
        version.RowVersion.Should().Be(returnedRowVersion, "klient dostaje końcowy rowVersion zapisu");
    }

    [Fact]
    public async Task The_same_follow_up_listed_twice_is_a_duplicate()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);
        var item = new FollowUpItem("quiz", SampleIds.Id2, "Quiz", null, false);

        var response = await SaveAsync(_author, versionId, rowVersion, Command("Akapit.") with
        {
            FollowUps = [item, new FollowUpItem("exercise", SampleIds.Id2, "Ćwiczenie", null, false), item with { Label = "Znowu" }],
        });

        var json = await response.ShouldBeValidationErrorAsync("duplicate_value", field: "followUps[2]");
        json.GetProperty("errors").GetArrayLength().Should().Be(1, "ten sam kod innego rodzaju to inna pozycja");
    }

    [Theory]
    [InlineData("experiences")]
    [InlineData("tags")]
    [InlineData("persons")]
    [InlineData("sources")]
    [InlineData("followUps")]
    [InlineData("requiredQuizCodes")]
    public async Task Collections_are_capped_at_100_items(string field)
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);
        var many = Enumerable.Range(0, 101).ToList();
        var command = field switch
        {
            "experiences" => Command("Akapit.") with { Experiences = [.. many.Select(i => $"e{i}")] },
            "tags" => Command("Akapit.") with { Tags = [.. many.Select(i => $"t{i}")] },
            "persons" => Command("Akapit.") with { Persons = [.. many.Select(i => new PersonRef($"p{i}", "author"))] },
            "sources" => Command("Akapit.") with { Sources = [.. many.Select(i => new SourceItem($"z{i}", "Tekst", null, null))] },
            "followUps" => Command("Akapit.") with { FollowUps = [.. many.Select(i => new FollowUpItem("quiz", ExternalId.Format(new Guid(i, 0, 0, new byte[8])), "Quiz", null, false))] },
            _ => Command("Akapit.") with { RequiredQuizCodes = [.. many.Select(_ => SampleIds.Id1)] },
        };

        var response = await SaveAsync(_author, versionId, rowVersion, command);

        await response.ShouldBeValidationErrorAsync("too_large", field: field);
    }

    [Fact]
    public async Task A_request_body_over_2_mb_is_413()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);

        await using var host = fixture.WithKestrel();
        using var author = MaterialsAppFixture.CreateKestrelClient(host, TestIdentity.Admin("author"));

        var response = await SaveAsync(author, versionId, rowVersion, Command(new string('a', 2 * 1024 * 1024 + 1)));

        await response.ShouldBeProblemAsync(HttpStatusCode.RequestEntityTooLarge);
    }

    [Fact]
    public async Task Two_saves_with_the_same_if_match_conflict()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);

        var first = await SaveAsync(_author, versionId, rowVersion, Command("Pierwszy."));
        var second = await SaveAsync(_author, versionId, rowVersion, Command("Drugi."));

        first.StatusCode.Should().Be(HttpStatusCode.OK);
        await second.ShouldBeProblemAsync(HttpStatusCode.Conflict, "concurrency_conflict");
        (await LoadVersionAsync(fixture, versionId)).BodyMarkdown.Should().Be("Pierwszy.");
    }

    [Fact]
    public async Task A_stale_if_match_conflicts_even_when_the_save_repeats_what_is_stored()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);
        await SaveOkAsync(_author, versionId, rowVersion, Command("Pierwszy."));

        var repeated = await SaveAsync(_author, versionId, rowVersion, Command("Pierwszy."));

        await repeated.ShouldBeProblemAsync(HttpStatusCode.Conflict, "concurrency_conflict");
    }

    [Fact]
    public async Task The_returned_row_version_works_for_the_next_save_with_or_without_quotes()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);

        var next = await SaveOkAsync(_author, versionId, $"\"{rowVersion}\"", Command("Pierwszy."));
        await SaveOkAsync(_author, versionId, next, Command("Drugi."));

        (await LoadVersionAsync(fixture, versionId)).BodyMarkdown.Should().Be("Drugi.");
    }

    [Fact]
    public async Task Missing_if_match_is_428()
    {
        var (_, versionId, _) = await CreateDraftAsync(_author);

        var response = await SaveAsync(_author, versionId, null, Command("Akapit."));

        await response.ShouldBeProblemAsync(HttpStatusCode.PreconditionRequired, "if_match_required");
    }

    [Fact]
    public async Task Malformed_if_match_is_400()
    {
        var (_, versionId, _) = await CreateDraftAsync(_author);

        var response = await SaveAsync(_author, versionId, "to-nie-base64!", Command("Akapit."));

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_if_match");
    }

    [Theory]
    [InlineData(VersionState.InReview)]
    [InlineData(VersionState.Approved)]
    [InlineData(VersionState.Published)]
    [InlineData(VersionState.Withdrawn)]
    public async Task Only_a_draft_can_be_saved(VersionState state)
    {
        var (_, versionId, _) = await CreateDraftAsync(_author);
        await SetStateAsync(fixture, versionId, state);
        var rowVersion = (await LoadVersionAsync(fixture, versionId)).RowVersion;

        var response = await SaveAsync(_author, versionId, rowVersion, Command("Akapit."));

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "version_not_editable");
    }

    [Fact]
    public async Task Saving_an_unknown_version_is_404()
    {
        var response = await SaveAsync(_author, Guid.NewGuid(), "AAAAAAAAB9E=", Command("Akapit."));

        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task Getting_an_unknown_version_is_404()
    {
        var response = await _author.GetAsync($"{Routes.Editorial.Versions}/{Guid.NewGuid()}", Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task A_malformed_body_is_400_problem()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);
        var request = new HttpRequestMessage(HttpMethod.Put, $"{Routes.Editorial.Versions}/{versionId}")
        {
            Content = new StringContent("{ nie json", System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation("If-Match", rowVersion);

        var response = await _author.SendAsync(request, Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "bad_request");
    }

    [Fact]
    public async Task A_reviewer_cannot_save_and_a_reader_token_cannot_use_admin_endpoints()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);
        using var reviewer = fixture.CreateClient(TestIdentity.Admin("reviewer"));
        using var reader = fixture.CreateClient(TestIdentity.Reader("user-1", "mental", "pl"));

        await (await SaveAsync(reviewer, versionId, rowVersion, Command("Akapit."))).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await SaveAsync(reader, versionId, rowVersion, Command("Akapit."))).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await reader.GetAsync($"{Routes.Editorial.Versions}/{versionId}", Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
    }

    private async Task<(Guid ContentId, Guid Pl1, Guid En1)> ArrangeTranslationAsync()
    {
        var (contentId, pl1, rowVersion) = await CreateDraftAsync(_author);
        await SaveOkAsync(_author, pl1, rowVersion, Command("Akapit."));
        await SetStateAsync(fixture, pl1, VersionState.Published);
        var (en1, _) = await CreateVersionAsync(_author, contentId, "en", pl1);
        return (contentId, pl1, en1);
    }

    private async Task<Guid> AddNextPlVersionAsync(Guid contentId, VersionState state, bool major)
    {
        var (id, _) = await CreateVersionAsync(_author, contentId, "pl");
        await SetStateAsync(fixture, id, state, major);
        return id;
    }

    [Fact]
    public async Task A_translation_is_not_stale_without_a_later_major_publication()
    {
        var (contentId, pl1, en1) = await ArrangeTranslationAsync();
        await SetStateAsync(fixture, pl1, VersionState.Withdrawn);
        await AddNextPlVersionAsync(contentId, VersionState.Published, major: false);
        await AddNextPlVersionAsync(contentId, VersionState.Draft, major: true); // szkic, nieopublikowany

        (await GetJsonAsync(_author, $"{Routes.Editorial.Versions}/{en1}")).GetProperty("isStale").GetBoolean().Should().BeFalse();
    }

    [Theory]
    [InlineData(VersionState.Published)]
    [InlineData(VersionState.Withdrawn)]
    public async Task A_translation_is_stale_after_a_later_major_publication_in_the_source_language(VersionState laterState)
    {
        var (contentId, pl1, en1) = await ArrangeTranslationAsync();
        await SetStateAsync(fixture, pl1, VersionState.Withdrawn);
        await AddNextPlVersionAsync(contentId, laterState, major: true);

        (await GetJsonAsync(_author, $"{Routes.Editorial.Versions}/{en1}")).GetProperty("isStale").GetBoolean().Should().BeTrue();
        var rowVersion = (await GetJsonAsync(_author, $"{Routes.Editorial.Versions}/{en1}")).GetProperty("rowVersion").GetString()!;
        var response = await SaveAsync(_author, en1, rowVersion, Command("Paragraph."));
        (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("isStale").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Saving_updates_the_content_timestamp()
    {
        var (contentId, versionId, rowVersion) = await CreateDraftAsync(_author);
        var before = await fixture.WithTestDbAsync(db => db.Contents.Where(c => c.Id == ContentId.From(contentId)).Select(c => c.UpdatedAt).SingleAsync(Ct));

        await SaveOkAsync(_author, versionId, rowVersion, Command("Akapit."));

        var after = await fixture.WithTestDbAsync(db => db.Contents.Where(c => c.Id == ContentId.From(contentId)).Select(c => c.UpdatedAt).SingleAsync(Ct));
        after.Should().BeAfter(before);
    }
}
