using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Materials.Catalog.Application.Features.Versions;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Tests.Domain.Markup;
using Materials.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.Tests.Integration.Catalog.AdminApi;

namespace Materials.Tests.Integration.Catalog;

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

    /// <summary>Szkic materiału z wersją używającą danego tagu i osoby (po polsku).</summary>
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
        => fixture.WithCatalogAsync(db => db.Contents.Where(c => c.Id == contentId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsDeleted, true), Ct));

    // --- tagi ---

    [Fact]
    public async Task Put_tag_creates_then_updates()
    {
        var created = await Put("/admin/tags/sen/pl", new { name = "Sen" });
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        (await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("name").GetString().Should().Be("Sen");

        var updated = await Put("/admin/tags/sen/pl", new { name = "Sen i odpoczynek" });
        updated.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await GetJsonAsync(_editor, "/admin/tags/sen/pl");
        (json.GetProperty("code").GetString(), json.GetProperty("language").GetString(), json.GetProperty("name").GetString())
            .Should().Be(("sen", "pl", "Sen i odpoczynek"));
        (await fixture.WithCatalogAsync(db => db.Tags.CountAsync(Ct))).Should().Be(1);
    }

    [Theory]
    [InlineData("/admin/tags/Sen/pl", "Sen", "invalid_value", "code")]
    [InlineData("/admin/tags/sen_dobry/pl", "Sen", "invalid_value", "code")]
    [InlineData("/admin/tags/sen/pl", "", "required", "name")]
    [InlineData("/admin/tags/sen/de", "Sen", "unknown_language", "language")]
    public async Task Put_tag_validates_code_name_and_language(string url, string name, string error, string field)
    {
        await (await Put(url, new { name })).ShouldBeValidationErrorAsync(error, field: field);
        (await fixture.WithCatalogAsync(db => db.Tags.CountAsync(Ct))).Should().Be(0);
    }

    [Fact]
    public async Task A_code_longer_than_64_characters_is_rejected()
    {
        await (await Put($"/admin/tags/{new string('a', 65)}/pl", new { name = "X" })).ShouldBeValidationErrorAsync("invalid_value", field: "code");
    }

    [Fact]
    public async Task Tags_are_listed_by_language_with_a_cursor()
    {
        foreach (var code in new[] { "a", "b", "c" })
            await Put($"/admin/tags/{code}/pl", new { name = code.ToUpperInvariant() });
        await Put("/admin/tags/a/en", new { name = "A" });

        var page1 = await GetJsonAsync(_editor, "/admin/tags?language=pl&limit=2");
        page1.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("code").GetString()).Should().Equal("a", "b");
        var cursor = page1.GetProperty("nextCursor").GetString()!;
        var page2 = await GetJsonAsync(_editor, $"/admin/tags?language=pl&limit=2&cursor={Uri.EscapeDataString(cursor)}");
        page2.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("code").GetString()).Should().Equal("c");
        page2.GetProperty("nextCursor").ValueKind.Should().Be(JsonValueKind.Null);

        (await GetJsonAsync(_editor, "/admin/tags")).GetProperty("items").GetArrayLength().Should().Be(4);
        await (await _editor.GetAsync("/admin/tags?cursor=zly", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_cursor");
    }

    [Fact]
    public async Task Get_and_delete_of_an_unknown_tag_are_404()
    {
        await (await _editor.GetAsync("/admin/tags/nie-ma/pl", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await Delete("/admin/tags/nie-ma/pl")).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task A_tag_used_by_a_live_content_cannot_be_deleted()
    {
        await Put("/admin/tags/sen/pl", new { name = "Sen" });
        await Put("/admin/tags/sen/en", new { name = "Sleep" });
        await Put("/admin/persons/anna/pl", new { name = "Anna" });
        var (contentId, _) = await UseTagAndPersonAsync("sen", "anna");

        await (await Delete("/admin/tags/sen/pl")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "in_use");
        (await Delete("/admin/tags/sen/en")).StatusCode.Should().Be(HttpStatusCode.NoContent, "wersja używa tagu tylko po polsku");

        await SoftDeleteContentAsync(contentId);
        (await Delete("/admin/tags/sen/pl")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await fixture.WithCatalogAsync(db => db.Tags.CountAsync(Ct))).Should().Be(0);
    }

    // --- osoby ---

    [Fact]
    public async Task Put_person_stores_the_photo_as_a_guid_and_returns_base62()
    {
        var response = await Put("/admin/persons/anna/pl", new { name = "dr Anna Przykładowa", title = "lekarka", bio = "Bio", photoMediaCode = SampleIds.FazySnu });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var person = await fixture.WithCatalogAsync(db => db.People.SingleAsync(Ct));
        person.PhotoMediaId.Should().Be(SampleIds.FazySnuGuid);
        var json = await GetJsonAsync(_editor, "/admin/persons/anna/pl");
        json.GetProperty("photoMediaCode").GetString().Should().Be(SampleIds.FazySnu);
        json.GetProperty("title").GetString().Should().Be("lekarka");
        json.GetProperty("bio").GetString().Should().Be("Bio");

        (await Put("/admin/persons/anna/pl", new { name = "Anna", photoMediaCode = (string?)null })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await fixture.WithCatalogAsync(db => db.People.SingleAsync(Ct))).PhotoMediaId.Should().BeNull();
        (await GetJsonAsync(_editor, "/admin/persons?language=pl")).GetProperty("items").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task Put_person_rejects_a_photo_code_that_is_not_base62()
    {
        await (await Put("/admin/persons/anna/pl", new { name = "Anna", photoMediaCode = "zdjecie-anny" }))
            .ShouldBeValidationErrorAsync("invalid_code", field: "photoMediaCode");
    }

    [Fact]
    public async Task A_person_used_by_a_live_content_cannot_be_deleted()
    {
        await Put("/admin/tags/sen/pl", new { name = "Sen" });
        await Put("/admin/persons/anna/pl", new { name = "Anna" });
        var (contentId, _) = await UseTagAndPersonAsync("sen", "anna");

        await (await Delete("/admin/persons/anna/pl")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "in_use");
        await SoftDeleteContentAsync(contentId);
        (await Delete("/admin/persons/anna/pl")).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    // --- pojęcia ---

    [Fact]
    public async Task Put_term_creates_updates_and_delete_is_soft()
    {
        (await Put("/admin/terms/melatonina/pl", new { name = "Melatonina", definition = "Hormon snu." })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Put("/admin/terms/melatonina/pl", new { name = "Melatonina", definition = "Hormon regulujący sen." })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await GetJsonAsync(_editor, "/admin/terms/melatonina/pl")).GetProperty("definition").GetString().Should().Be("Hormon regulujący sen.");

        (await Delete("/admin/terms/melatonina/pl")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var row = await fixture.WithCatalogAsync(db => db.Terms.IgnoreQueryFilters().SingleAsync(Ct));
        row.IsDeleted.Should().BeTrue();
        await (await _editor.GetAsync("/admin/terms/melatonina/pl", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        (await GetJsonAsync(_editor, "/admin/terms")).GetProperty("items").GetArrayLength().Should().Be(0);
        await (await Delete("/admin/terms/melatonina/pl")).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");

        // Ponowny PUT przywraca pojęcie (ten sam wiersz, bo klucz naturalny jest unikalny).
        (await Put("/admin/terms/melatonina/pl", new { name = "Melatonina", definition = "Nowa." })).StatusCode.Should().Be(HttpStatusCode.Created);
        var revived = await fixture.WithCatalogAsync(db => db.Terms.IgnoreQueryFilters().SingleAsync(Ct));
        (revived.Id, revived.IsDeleted, revived.Definition).Should().Be((row.Id, false, "Nowa."));
    }

    [Fact]
    public async Task Put_term_requires_name_and_definition()
    {
        var response = await Put("/admin/terms/melatonina/pl", new { name = "", definition = "" });

        await response.ShouldBeValidationErrorAsync("required", field: "name");
        await response.ShouldBeValidationErrorAsync("required", field: "definition");
    }

    [Fact]
    public async Task A_term_used_by_a_published_version_in_that_language_cannot_be_deleted()
    {
        await Put("/admin/terms/melatonina/pl", new { name = "Melatonina", definition = "Hormon." });
        await Put("/admin/terms/melatonina/en", new { name = "Melatonin", definition = "Hormone." });
        var (_, versionId, rowVersion) = await CreateDraftAsync(_editor);
        await SaveOkAsync(_editor, versionId, rowVersion, Command("Zob. [melatonina](term:melatonina)."));
        await SetStateAsync(fixture, versionId, VersionState.Published);

        await (await Delete("/admin/terms/melatonina/pl")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "in_use");
        (await Delete("/admin/terms/melatonina/en")).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task A_term_used_only_by_drafts_can_be_deleted()
    {
        await Put("/admin/terms/melatonina/pl", new { name = "Melatonina", definition = "Hormon." });
        var (_, versionId, rowVersion) = await CreateDraftAsync(_editor);
        await SaveOkAsync(_editor, versionId, rowVersion, Command("Zob. [melatonina](term:melatonina)."));

        (await Delete("/admin/terms/melatonina/pl")).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    // --- experience i języki ---

    [Fact]
    public async Task Experiences_are_upserted_listed_and_deleted_when_unused()
    {
        (await Put("/admin/experiences/dieta", new { name = "Dieta" })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Put("/admin/experiences/dieta", new { name = "Dieta i sen" })).StatusCode.Should().Be(HttpStatusCode.OK);

        var list = await GetJsonAsync(_editor, "/admin/experiences");
        list.GetProperty("items").EnumerateArray().Select(i => (i.GetProperty("code").GetString(), i.GetProperty("name").GetString()))
            .Should().BeEquivalentTo([("dieta", "Dieta i sen"), ("fizjo", "Fizjo"), ("mental", "Mental")]);

        (await Delete("/admin/experiences/dieta")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await (await Delete("/admin/experiences/dieta")).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await Put("/admin/experiences/Dieta", new { name = "X" })).ShouldBeValidationErrorAsync("invalid_value", field: "code");
    }

    [Fact]
    public async Task An_experience_used_by_a_version_cannot_be_deleted()
    {
        await Put("/admin/tags/sen/pl", new { name = "Sen" });
        await Put("/admin/persons/anna/pl", new { name = "Anna" });
        await UseTagAndPersonAsync("sen", "anna"); // experience "mental"

        await (await Delete("/admin/experiences/mental")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "in_use");
    }

    [Fact]
    public async Task Languages_are_upserted_with_a_valid_collation()
    {
        (await Put("/admin/languages/de", new { name = "Deutsch", collation = "Latin1_General_100_CI_AI" })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Put("/admin/languages/de", new { name = "Niemiecki", collation = "German_PhoneBook_100_CI_AI" })).StatusCode.Should().Be(HttpStatusCode.OK);

        var list = await GetJsonAsync(_editor, "/admin/languages");
        list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("code").GetString()).Should().BeEquivalentTo(["de", "en", "pl"]);
        list.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("code").GetString() == "de")
            .GetProperty("collation").GetString().Should().Be("German_PhoneBook_100_CI_AI");

        // Nowy język od razu działa w słownikach.
        (await Put("/admin/tags/schlaf/de", new { name = "Schlaf" })).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Theory]
    [InlineData("Polish_100_CI_AI; DROP TABLE x", "invalid_value")]
    [InlineData("", "invalid_value")]
    [InlineData("Nie_Ma_Takiej_Kolacji", "unknown_collation")]
    public async Task Language_collation_is_validated(string collation, string error)
    {
        await (await Put("/admin/languages/de", new { name = "Deutsch", collation })).ShouldBeValidationErrorAsync(error, field: "collation");
    }

    [Fact]
    public async Task A_language_in_use_cannot_be_deleted()
    {
        await Put("/admin/languages/de", new { name = "Deutsch", collation = "Latin1_General_100_CI_AI" });
        await CreateDraftAsync(_editor, "sen", "de");
        await Put("/admin/languages/cs", new { name = "Čeština", collation = "Czech_100_CI_AI" });
        await Put("/admin/tags/spanek/cs", new { name = "Spánek" });

        await (await Delete("/admin/languages/de")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "in_use");
        await (await Delete("/admin/languages/cs")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "in_use");
        await Delete("/admin/tags/spanek/cs");
        (await Delete("/admin/languages/cs")).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    // --- równoległe PUT tego samego klucza ---

    public static TheoryData<string, string> ParallelUpserts => new()
    {
        { "/admin/tags/rownolegly/pl", """{"name":"Tag"}""" },
        { "/admin/persons/rownolegla/pl", """{"name":"Osoba"}""" },
        { "/admin/terms/rownolegle/pl", """{"name":"Pojęcie","definition":"Definicja."}""" },
        { "/admin/experiences/rownolegle", """{"name":"Experience"}""" },
        { "/admin/languages/xx", """{"name":"Język","collation":"Latin1_General_100_CI_AI"}""" },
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
        var kind = url.Split('/')[2];
        var rows = await fixture.WithCatalogAsync(db => kind switch
        {
            "tags" => db.Tags.CountAsync(t => t.Code == "rownolegly", Ct),
            "persons" => db.People.CountAsync(p => p.Code == "rownolegla", Ct),
            "terms" => db.Terms.IgnoreQueryFilters().CountAsync(t => t.Code == "rownolegle", Ct),
            "experiences" => db.Experiences.CountAsync(e => e.Code == "rownolegle", Ct),
            _ => db.Languages.CountAsync(l => l.Code == "xx", Ct),
        });
        rows.Should().Be(1);
    }

    // --- role ---

    [Theory]
    [InlineData("author")]
    [InlineData("reviewer")]
    public async Task Only_editor_and_operator_change_dictionaries(string role)
    {
        using var client = fixture.CreateClient(TestIdentity.Admin(role));

        await (await client.PutAsJsonAsync("/admin/tags/sen/pl", new { name = "Sen" }, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
        await (await client.PutAsJsonAsync("/admin/experiences/dieta", new { name = "Dieta" }, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
        await (await client.DeleteAsync("/admin/languages/en", Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
        (await client.GetAsync("/admin/tags", Ct)).StatusCode.Should().Be(HttpStatusCode.OK, "odczyt słowników jest dla każdej roli panelu");
    }

    [Fact]
    public async Task Operator_changes_dictionaries()
    {
        using var client = fixture.CreateClient(TestIdentity.Admin("operator"));

        (await client.PutAsJsonAsync("/admin/terms/sen/pl", new { name = "Sen", definition = "Stan." }, Ct)).StatusCode.Should().Be(HttpStatusCode.Created);
        (await client.DeleteAsync("/admin/terms/sen/pl", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
}
