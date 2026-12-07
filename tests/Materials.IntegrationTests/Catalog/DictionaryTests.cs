using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Materials.Application.Features.ContentVersions.SaveVersion;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.Courses;
using Materials.Domain.Tests.Markup;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.IntegrationTests.Catalog.AdminApi;

namespace Materials.IntegrationTests.Catalog;

[Collection("app")]
public class DictionaryTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _editor = fixture.CreateClient(TestIdentity.Admin("editor"));

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _editor.Dispose();
        return ValueTask.CompletedTask;
    }

    private Task<HttpResponseMessage> Put(string url, object body) => _editor.PutAsJsonAsync(url, body, Ct);

    private Task<HttpResponseMessage> Delete(string url) => _editor.DeleteAsync(url, Ct);

    private async Task<(Guid ContentId, Guid VersionId)> UseTagAndPersonAsync(string tag, string person)
    {
        var (contentId, versionId, rowVersion) = await CreateDraftAsync(_editor);
        await SaveOkAsync(_editor, versionId, rowVersion, Command("Akapit.") with
        {
            Tags = [tag], Persons = [new PersonRef(person, "author")], Experiences = ["mental"],
        });
        return (contentId, versionId);
    }

    private Task SoftDeleteContentAsync(Guid contentId)
        => fixture.WithTestDbAsync(db => db.Contents.Where(c => c.Id == ContentId.From(contentId))
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsDeleted, true), Ct));

    [Fact]
    public async Task Put_tag_creates_then_updates()
    {
        var created = await Put($"{Routes.Editorial.Tags}/sen/pl", new { name = "Sen" });
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        (await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("name").GetString().Should().Be("Sen");

        var updated = await Put($"{Routes.Editorial.Tags}/sen/pl", new { name = "Sen i odpoczynek" });
        updated.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await GetJsonAsync(_editor, $"{Routes.Editorial.Tags}/sen/pl");
        (json.GetProperty("code").GetString(), json.GetProperty("language").GetString(), json.GetProperty("name").GetString())
            .Should().Be(("sen", "pl", "Sen i odpoczynek"));
        (await fixture.WithTestDbAsync(db => db.Tags.CountAsync(Ct))).Should().Be(1);
    }

    [Theory]
    [InlineData($"{Routes.Editorial.Tags}/Sen/pl", "Sen", "invalid_value", "code")]
    [InlineData($"{Routes.Editorial.Tags}/sen_dobry/pl", "Sen", "invalid_value", "code")]
    [InlineData($"{Routes.Editorial.Tags}/sen/pl", "", "required", "name")]
    [InlineData($"{Routes.Editorial.Tags}/sen/de", "Sen", "unknown_language", "language")]
    [InlineData($"{Routes.Editorial.Tags}/sen/PL", "Sen", "invalid_value", "language")]
    public async Task Put_tag_validates_code_name_and_language(string url, string name, string error, string field)
    {
        await (await Put(url, new { name })).ShouldBeValidationErrorAsync(error, field: field);
        (await fixture.WithTestDbAsync(db => db.Tags.CountAsync(Ct))).Should().Be(0);
    }

    [Fact]
    public async Task A_code_longer_than_64_characters_is_rejected()
    {
        await (await Put($"{Routes.Editorial.Tags}/{new string('a', 65)}/pl", new { name = "X" })).ShouldBeValidationErrorAsync("invalid_value", field: "code");
    }

    [Fact]
    public async Task Tags_are_listed_by_language_with_a_cursor()
    {
        foreach (var code in new[] { "a", "b", "c" })
            await Put($"{Routes.Editorial.Tags}/{code}/pl", new { name = code.ToUpperInvariant() });
        await Put($"{Routes.Editorial.Tags}/a/en", new { name = "A" });

        var page1 = await GetJsonAsync(_editor, $"{Routes.Editorial.Tags}?language=pl&limit=2");
        page1.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("code").GetString()).Should().Equal("a", "b");
        var cursor = page1.GetProperty("nextCursor").GetString()!;
        var page2 = await GetJsonAsync(_editor, $"{Routes.Editorial.Tags}?language=pl&limit=2&cursor={Uri.EscapeDataString(cursor)}");
        page2.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("code").GetString()).Should().Equal("c");
        page2.GetProperty("nextCursor").ValueKind.Should().Be(JsonValueKind.Null);

        (await GetJsonAsync(_editor, Routes.Editorial.Tags)).GetProperty("items").GetArrayLength().Should().Be(4);
        await (await _editor.GetAsync($"{Routes.Editorial.Tags}?cursor=zly", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_cursor");
        (await GetJsonAsync(_editor, $"{Routes.Editorial.Tags}?limit=200")).GetProperty("items").GetArrayLength().Should().Be(4);
        await (await _editor.GetAsync($"{Routes.Editorial.Tags}?limit=201", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_parameter");
        await (await _editor.GetAsync($"{Routes.Editorial.ReviewDue}?limit=51", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_parameter");
    }

    [Fact]
    public async Task Get_and_delete_of_an_unknown_tag_are_404()
    {
        await (await _editor.GetAsync($"{Routes.Editorial.Tags}/nie-ma/pl", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await Delete($"{Routes.Editorial.Tags}/nie-ma/pl")).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
    }

    [Theory]
    [InlineData($"{Routes.Editorial.Tags}/Sen/pl", "code")]
    [InlineData($"{Routes.Editorial.Tags}/sen/PL", "language")]
    [InlineData($"{Routes.Editorial.Persons}/Anna/pl", "code")]
    [InlineData($"{Routes.Editorial.Terms}/sen/p_l", "language")]
    public async Task Get_and_delete_with_a_malformed_code_or_language_name_the_field(string url, string field)
    {
        await (await _editor.GetAsync(url, Ct)).ShouldBeValidationErrorAsync("invalid_value", field: field);
        await (await Delete(url)).ShouldBeValidationErrorAsync("invalid_value", field: field);
    }

    [Theory]
    [InlineData($"{Routes.Editorial.Experiences}/MENTAL")]
    [InlineData($"{Routes.Editorial.Languages}/p_l")]
    public async Task Deleting_an_experience_or_language_with_a_malformed_code_names_the_field(string url)
        => await (await Delete(url)).ShouldBeValidationErrorAsync("invalid_value", field: "code");

    [Theory]
    [InlineData(Routes.Editorial.Tags)]
    [InlineData(Routes.Editorial.Persons)]
    [InlineData(Routes.Editorial.Terms)]
    [InlineData(Routes.Editorial.Contents)]
    [InlineData(Routes.Editorial.Courses)]
    public async Task A_language_filter_that_is_not_a_code_is_refused(string url)
    {
        await (await _editor.GetAsync($"{url}?language=PL", Ct)).ShouldBeValidationErrorAsync("invalid_value", field: "language");
        (await _editor.GetAsync($"{url}?language=de", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_tag_used_by_a_live_content_cannot_be_deleted()
    {
        await Put($"{Routes.Editorial.Tags}/sen/pl", new { name = "Sen" });
        await Put($"{Routes.Editorial.Tags}/sen/en", new { name = "Sleep" });
        await Put($"{Routes.Editorial.Persons}/anna/pl", new { name = "Anna" });
        var (contentId, _) = await UseTagAndPersonAsync("sen", "anna");

        await (await Delete($"{Routes.Editorial.Tags}/sen/pl")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "in_use");
        (await Delete($"{Routes.Editorial.Tags}/sen/en")).StatusCode.Should().Be(HttpStatusCode.NoContent, "wersja używa tagu tylko po polsku");

        await SoftDeleteContentAsync(contentId);
        (await Delete($"{Routes.Editorial.Tags}/sen/pl")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await fixture.WithTestDbAsync(db => db.Tags.CountAsync(Ct))).Should().Be(0);
    }

    [Fact]
    public async Task A_tag_used_by_a_live_course_cannot_be_deleted()
    {
        await Put($"{Routes.Editorial.Tags}/sen/pl", new { name = "Sen" });
        await Put($"{Routes.Editorial.Tags}/sen/en", new { name = "Sleep" });
        var (courseId, versionId, rowVersion) = await CourseApi.CreateCourseDraftAsync(_editor);
        await CourseApi.SaveCourseOkAsync(_editor, versionId, rowVersion, CourseApi.CourseCommand() with { Tags = ["sen"] });

        await (await Delete($"{Routes.Editorial.Tags}/sen/pl")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "in_use");
        (await Delete($"{Routes.Editorial.Tags}/sen/en")).StatusCode.Should().Be(HttpStatusCode.NoContent, "wersja kursu używa tagu tylko po polsku");

        await fixture.WithTestDbAsync(db => db.Courses.Where(c => c.Id == CourseId.From(courseId)).ExecuteUpdateAsync(s => s.SetProperty(c => c.IsDeleted, true), Ct));
        (await Delete($"{Routes.Editorial.Tags}/sen/pl")).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Put_person_stores_the_photo_as_a_guid_and_returns_base62()
    {
        var response = await Put($"{Routes.Editorial.Persons}/anna/pl", new { name = "dr Anna Przykładowa", title = "lekarka", bio = "Bio", photoMediaCode = SampleIds.FazySnu });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var person = await fixture.WithTestDbAsync(db => db.People.SingleAsync(Ct));
        person.PhotoMediaId.Should().Be(SampleIds.FazySnuGuid);
        var json = await GetJsonAsync(_editor, $"{Routes.Editorial.Persons}/anna/pl");
        json.GetProperty("photoMediaCode").GetString().Should().Be(SampleIds.FazySnu);
        json.GetProperty("title").GetString().Should().Be("lekarka");
        json.GetProperty("bio").GetString().Should().Be("Bio");

        (await Put($"{Routes.Editorial.Persons}/anna/pl", new { name = "Anna", photoMediaCode = (string?)null })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await fixture.WithTestDbAsync(db => db.People.SingleAsync(Ct))).PhotoMediaId.Should().BeNull();
        (await GetJsonAsync(_editor, $"{Routes.Editorial.Persons}?language=pl")).GetProperty("items").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task Put_person_rejects_a_photo_code_that_is_not_base62()
    {
        await (await Put($"{Routes.Editorial.Persons}/anna/pl", new { name = "Anna", photoMediaCode = "zdjecie-anny" }))
            .ShouldBeValidationErrorAsync("invalid_code", field: "photoMediaCode");
    }

    [Fact]
    public async Task A_person_used_by_a_live_content_cannot_be_deleted()
    {
        await Put($"{Routes.Editorial.Tags}/sen/pl", new { name = "Sen" });
        await Put($"{Routes.Editorial.Persons}/anna/pl", new { name = "Anna" });
        var (contentId, _) = await UseTagAndPersonAsync("sen", "anna");

        await (await Delete($"{Routes.Editorial.Persons}/anna/pl")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "in_use");
        await SoftDeleteContentAsync(contentId);
        (await Delete($"{Routes.Editorial.Persons}/anna/pl")).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Put_term_creates_updates_and_delete_is_soft()
    {
        (await Put($"{Routes.Editorial.Terms}/melatonina/pl", new { name = "Melatonina", definition = "Hormon snu." })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Put($"{Routes.Editorial.Terms}/melatonina/pl", new { name = "Melatonina", definition = "Hormon regulujący sen." })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await GetJsonAsync(_editor, $"{Routes.Editorial.Terms}/melatonina/pl")).GetProperty("definition").GetString().Should().Be("Hormon regulujący sen.");

        (await Delete($"{Routes.Editorial.Terms}/melatonina/pl")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var row = await fixture.WithTestDbAsync(db => db.Terms.IgnoreQueryFilters().SingleAsync(Ct));
        row.IsDeleted.Should().BeTrue();
        await (await _editor.GetAsync($"{Routes.Editorial.Terms}/melatonina/pl", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        (await GetJsonAsync(_editor, Routes.Editorial.Terms)).GetProperty("items").GetArrayLength().Should().Be(0);
        await (await Delete($"{Routes.Editorial.Terms}/melatonina/pl")).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");

        (await Put($"{Routes.Editorial.Terms}/melatonina/pl", new { name = "Melatonina", definition = "Nowa." })).StatusCode.Should().Be(HttpStatusCode.Created);
        var revived = await fixture.WithTestDbAsync(db => db.Terms.IgnoreQueryFilters().SingleAsync(Ct));
        (revived.Id, revived.IsDeleted, revived.Definition).Should().Be((row.Id, false, "Nowa."));
    }

    [Fact]
    public async Task Put_term_requires_name_and_definition()
    {
        var response = await Put($"{Routes.Editorial.Terms}/melatonina/pl", new { name = "", definition = "" });

        await response.ShouldBeValidationErrorAsync("required", field: "name");
        await response.ShouldBeValidationErrorAsync("required", field: "definition");
    }

    [Fact]
    public async Task A_term_used_by_a_published_version_in_that_language_cannot_be_deleted()
    {
        await Put($"{Routes.Editorial.Terms}/melatonina/pl", new { name = "Melatonina", definition = "Hormon." });
        await Put($"{Routes.Editorial.Terms}/melatonina/en", new { name = "Melatonin", definition = "Hormone." });
        var (_, versionId, rowVersion) = await CreateDraftAsync(_editor);
        await SaveOkAsync(_editor, versionId, rowVersion, Command("Zob. [melatonina](term:melatonina)."));
        await SetStateAsync(fixture, versionId, VersionState.Published);

        await (await Delete($"{Routes.Editorial.Terms}/melatonina/pl")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "in_use");
        (await Delete($"{Routes.Editorial.Terms}/melatonina/en")).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task A_term_used_by_a_published_course_version_in_that_language_cannot_be_deleted()
    {
        await Put($"{Routes.Editorial.Terms}/melatonina/pl", new { name = "Melatonina", definition = "Hormon." });
        await Put($"{Routes.Editorial.Terms}/melatonina/en", new { name = "Melatonin", definition = "Hormone." });
        var (_, versionId, rowVersion) = await CourseApi.CreateCourseDraftAsync(_editor);
        await CourseApi.SaveCourseOkAsync(_editor, versionId, rowVersion, CourseApi.CourseCommand() with { BodyMarkdown = "Zob. [melatonina](term:melatonina)." });
        await CourseApi.SetCourseStateAsync(fixture, versionId, VersionState.Published);

        await (await Delete($"{Routes.Editorial.Terms}/melatonina/pl")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "in_use");
        (await Delete($"{Routes.Editorial.Terms}/melatonina/en")).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task A_term_used_only_by_course_drafts_can_be_deleted()
    {
        await Put($"{Routes.Editorial.Terms}/melatonina/pl", new { name = "Melatonina", definition = "Hormon." });
        var (_, versionId, rowVersion) = await CourseApi.CreateCourseDraftAsync(_editor);
        await CourseApi.SaveCourseOkAsync(_editor, versionId, rowVersion, CourseApi.CourseCommand() with { BodyMarkdown = "Zob. [melatonina](term:melatonina)." });

        (await Delete($"{Routes.Editorial.Terms}/melatonina/pl")).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task A_term_used_only_by_drafts_can_be_deleted()
    {
        await Put($"{Routes.Editorial.Terms}/melatonina/pl", new { name = "Melatonina", definition = "Hormon." });
        var (_, versionId, rowVersion) = await CreateDraftAsync(_editor);
        await SaveOkAsync(_editor, versionId, rowVersion, Command("Zob. [melatonina](term:melatonina)."));

        (await Delete($"{Routes.Editorial.Terms}/melatonina/pl")).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Experiences_are_upserted_listed_and_deleted_when_unused()
    {
        (await Put($"{Routes.Editorial.Experiences}/dieta", new { name = "Dieta" })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Put($"{Routes.Editorial.Experiences}/dieta", new { name = "Dieta i sen" })).StatusCode.Should().Be(HttpStatusCode.OK);

        var list = await GetJsonAsync(_editor, Routes.Editorial.Experiences);
        list.GetProperty("items").EnumerateArray().Select(i => (i.GetProperty("code").GetString(), i.GetProperty("name").GetString()))
            .Should().BeEquivalentTo([("dieta", "Dieta i sen"), ("fizjo", "Fizjo"), ("mental", "Mental")]);

        (await Delete($"{Routes.Editorial.Experiences}/dieta")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await (await Delete($"{Routes.Editorial.Experiences}/dieta")).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await Put($"{Routes.Editorial.Experiences}/Dieta", new { name = "X" })).ShouldBeValidationErrorAsync("invalid_value", field: "code");
    }

    [Fact]
    public async Task An_experience_used_by_a_version_cannot_be_deleted()
    {
        await Put($"{Routes.Editorial.Tags}/sen/pl", new { name = "Sen" });
        await Put($"{Routes.Editorial.Persons}/anna/pl", new { name = "Anna" });
        await UseTagAndPersonAsync("sen", "anna"); // experience "mental"

        await (await Delete($"{Routes.Editorial.Experiences}/mental")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "in_use");
    }

    [Fact]
    public async Task Languages_are_upserted_with_a_valid_collation()
    {
        (await Put($"{Routes.Editorial.Languages}/de", new { name = "Deutsch", collation = "Latin1_General_100_CI_AI" })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Put($"{Routes.Editorial.Languages}/de", new { name = "Niemiecki", collation = "German_PhoneBook_100_CI_AI" })).StatusCode.Should().Be(HttpStatusCode.OK);

        var list = await GetJsonAsync(_editor, Routes.Editorial.Languages);
        list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("code").GetString()).Should().BeEquivalentTo(["de", "en", "pl"]);
        list.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("code").GetString() == "de")
            .GetProperty("collation").GetString().Should().Be("German_PhoneBook_100_CI_AI");

        (await Put($"{Routes.Editorial.Tags}/schlaf/de", new { name = "Schlaf" })).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Theory]
    [InlineData("Polish_100_CI_AI; DROP TABLE x", "invalid_value")]
    [InlineData("", "invalid_value")]
    [InlineData("Nie_Ma_Takiej_Kolacji", "unknown_collation")]
    public async Task Language_collation_is_validated(string collation, string error)
    {
        await (await Put($"{Routes.Editorial.Languages}/de", new { name = "Deutsch", collation })).ShouldBeValidationErrorAsync(error, field: "collation");
    }

    [Fact]
    public async Task A_language_in_use_cannot_be_deleted()
    {
        await Put($"{Routes.Editorial.Languages}/de", new { name = "Deutsch", collation = "Latin1_General_100_CI_AI" });
        await CreateDraftAsync(_editor, "sen", "de");
        await Put($"{Routes.Editorial.Languages}/cs", new { name = "Čeština", collation = "Czech_100_CI_AI" });
        await Put($"{Routes.Editorial.Tags}/spanek/cs", new { name = "Spánek" });

        await (await Delete($"{Routes.Editorial.Languages}/de")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "in_use");
        await (await Delete($"{Routes.Editorial.Languages}/cs")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "in_use");
        await Delete($"{Routes.Editorial.Tags}/spanek/cs");
        (await Delete($"{Routes.Editorial.Languages}/cs")).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    public static TheoryData<string, string> ParallelUpserts => new()
    {
        { $"{Routes.Editorial.Tags}/rownolegly/pl", """{"name":"Tag"}""" },
        { $"{Routes.Editorial.Persons}/rownolegla/pl", """{"name":"Osoba"}""" },
        { $"{Routes.Editorial.Terms}/rownolegle/pl", """{"name":"Pojęcie","definition":"Definicja."}""" },
        { $"{Routes.Editorial.Experiences}/rownolegle", """{"name":"Experience"}""" },
        { $"{Routes.Editorial.Languages}/xx", """{"name":"Język","collation":"Latin1_General_100_CI_AI"}""" },
    };

    [Theory]
    [MemberData(nameof(ParallelUpserts))]
    public async Task Parallel_puts_of_the_same_key_create_one_row_without_errors(string url, string body)
    {
        const int n = 8;

        var responses = await Task.WhenAll(Enumerable.Range(0, n).Select(_ =>
            _editor.PutAsync(url, new StringContent(body, System.Text.Encoding.UTF8, "application/json"), Ct)));

        var statuses = responses.Select(r => r.StatusCode).ToList();
        statuses.Should().OnlyContain(s => s == HttpStatusCode.Created || s == HttpStatusCode.OK, string.Join(", ", statuses));
        statuses.Count(s => s == HttpStatusCode.Created).Should().Be(1);
        var kind = url[(Routes.Editorial.Root.Length + 1)..].Split('/')[0];
        var rows = await fixture.WithTestDbAsync(db => kind switch
        {
            "tags" => db.Tags.CountAsync(t => t.Code == Dict("rownolegly"), Ct),
            "persons" => db.People.CountAsync(p => p.Code == Dict("rownolegla"), Ct),
            "terms" => db.Terms.CountAsync(t => t.Code == Dict("rownolegle"), Ct),
            "experiences" => db.Experiences.CountAsync(e => e.Code == Exp("rownolegle"), Ct),
            _ => db.Languages.CountAsync(l => l.Code == Lang("xx"), Ct),
        });
        rows.Should().Be(1);
    }

    [Theory]
    [InlineData("author")]
    [InlineData("reviewer")]
    public async Task Only_editor_and_operator_change_dictionaries(string role)
    {
        using var client = fixture.CreateClient(TestIdentity.Admin(role));

        await (await client.PutAsJsonAsync($"{Routes.Editorial.Tags}/sen/pl", new { name = "Sen" }, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await client.PutAsJsonAsync($"{Routes.Editorial.Experiences}/dieta", new { name = "Dieta" }, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await client.DeleteAsync($"{Routes.Editorial.Languages}/en", Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        (await client.GetAsync(Routes.Editorial.Tags, Ct)).StatusCode.Should().Be(HttpStatusCode.OK, "odczyt słowników jest dla każdej roli panelu");
    }

    [Fact]
    public async Task Operator_changes_dictionaries()
    {
        using var client = fixture.CreateClient(TestIdentity.Admin("operator"));

        (await client.PutAsJsonAsync($"{Routes.Editorial.Terms}/sen/pl", new { name = "Sen", definition = "Stan." }, Ct)).StatusCode.Should().Be(HttpStatusCode.Created);
        (await client.DeleteAsync($"{Routes.Editorial.Terms}/sen/pl", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
}
