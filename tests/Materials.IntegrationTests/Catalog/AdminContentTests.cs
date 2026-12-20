using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Materials.Application.Features.ContentVersions.SaveVersion;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Tests.Markup;
using Materials.Domain.Contents;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.IntegrationTests.Catalog.AdminApi;

namespace Materials.IntegrationTests.Catalog;

[Collection("app")]
public class AdminContentTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _author = fixture.CreateClient(TestIdentity.Admin("author", "autor-7"));

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _author.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Creating_a_content_returns_201_with_id_and_location()
    {
        var response = await _author.PostAsJsonAsync(Routes.Editorial.Contents, new { type = "audio" }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
        response.Headers.Location!.ToString().Should().Be($"{Routes.Editorial.Contents}/{id}");
        var content = await fixture.WithTestDbAsync(db => db.Contents.SingleAsync(c => c.Id == ContentId.From(id), Ct));
        content.Type.Should().Be(ContentType.Audio);
    }

    [Theory]
    [InlineData("podcast")]
    [InlineData("lesson")]
    public async Task An_invalid_type_is_422(string type)
    {
        var response = await _author.PostAsJsonAsync(Routes.Editorial.Contents, new { type }, Ct);

        await response.ShouldBeValidationErrorAsync("invalid_value", field: "type");
        (await fixture.WithTestDbAsync(db => db.Contents.CountAsync(Ct))).Should().Be(0);
    }

    [Fact]
    public async Task A_new_version_is_an_empty_draft_numbered_per_language_and_logged()
    {
        var contentId = await CreateContentAsync(_author, "sen");

        var response = await _author.PostAsJsonAsync($"{Routes.Editorial.Contents}/{contentId}/versions", new { language = "pl" }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var versionId = json.GetProperty("id").GetGuid();
        json.GetProperty("versionNo").GetInt32().Should().Be(1);
        response.Headers.Location!.ToString().Should().Be($"{Routes.Editorial.Versions}/{versionId}");
        var version = await LoadVersionAsync(fixture, versionId);
        version.State.Should().Be(VersionState.Draft);
        version.Language.Should().Be("pl");
        version.BodyMarkdown.Should().BeEmpty();
        version.SourceVersionId.Should().BeNull();
        version.BodyFormatVersion.Should().Be(1);
        version.Experiences.Should().BeEmpty();
        version.References.Should().BeEmpty();
        var log = (await fixture.OfContentVersionAsync(versionId)).Single();
        (log.FromState, log.ToState, log.UserId).Should().Be((null, VersionState.Draft, "autor-7"));

        var (enId, _) = await CreateVersionAsync(_author, contentId, "en");
        (await LoadVersionAsync(fixture, enId)).VersionNo.Should().Be(1);
    }

    [Theory]
    [InlineData(VersionState.Draft)]
    [InlineData(VersionState.InReview)]
    [InlineData(VersionState.Approved)]
    public async Task Only_one_open_version_per_language_is_allowed(VersionState openState)
    {
        var (contentId, versionId, _) = await CreateDraftAsync(_author);
        await SetStateAsync(fixture, versionId, openState);

        var response = await _author.PostAsJsonAsync($"{Routes.Editorial.Contents}/{contentId}/versions", new { language = "pl" }, Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "open_version_exists");
    }

    [Fact]
    public async Task The_next_version_number_follows_the_highest_in_that_language()
    {
        var (contentId, v1, _) = await CreateDraftAsync(_author);
        await SetStateAsync(fixture, v1, VersionState.Published);

        var (v2, _) = await CreateVersionAsync(_author, contentId, "pl");

        (await LoadVersionAsync(fixture, v2)).VersionNo.Should().Be(2);
    }

    [Fact]
    public async Task Version_for_unknown_language_is_422_and_for_unknown_content_404()
    {
        var contentId = await CreateContentAsync(_author, "sen");

        await (await _author.PostAsJsonAsync($"{Routes.Editorial.Contents}/{contentId}/versions", new { language = "de" }, Ct))
            .ShouldBeValidationErrorAsync("unknown_language", field: "language");
        await (await _author.PostAsJsonAsync($"{Routes.Editorial.Contents}/{contentId}/versions", new { language = "PL" }, Ct))
            .ShouldBeValidationErrorAsync("invalid_value", field: "language");
        await (await _author.PostAsJsonAsync($"{Routes.Editorial.Contents}/{Guid.NewGuid()}/versions", new { language = "pl" }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task From_version_must_belong_to_the_same_content()
    {
        var (_, otherVersion, _) = await CreateDraftAsync(_author, "inny");
        var contentId = await CreateContentAsync(_author, "sen");

        await (await _author.PostAsJsonAsync($"{Routes.Editorial.Contents}/{contentId}/versions", new { language = "pl", fromVersionId = otherVersion }, Ct))
            .ShouldBeValidationErrorAsync("unknown_version", field: "fromVersionId");
        await (await _author.PostAsJsonAsync($"{Routes.Editorial.Contents}/{contentId}/versions", new { language = "pl", fromVersionId = Guid.NewGuid() }, Ct))
            .ShouldBeValidationErrorAsync("unknown_version", field: "fromVersionId");
    }

    private async Task<(Guid ContentId, Guid VersionId)> ArrangeFullPublishedVersionAsync()
    {
        await AddTermAsync(fixture, "melatonina");
        var drzemki = await AddContentAsync(fixture, "drzemki");
        await AddTagAsync(fixture, "sen");
        await AddPersonAsync(fixture, "anna");
        var (contentId, versionId, rowVersion) = await CreateDraftAsync(_author);
        var body = $"## Sen {{#s1}}\n\nZa sen odpowiada [melatonina](term:melatonina) [1](cite:z1).\n\n![Fazy](media:{SampleIds.FazySnu})\n\n"
                   + $":::embed{{#e1 kind=quiz code={SampleIds.SenQuiz1}}}\n:::\n\n:::content{{#m1 code={drzemki}}}\n:::\n";
        await SaveOkAsync(_author, versionId, rowVersion, Command(body, "Sen dobry") with
        {
            Summary = "Opis", DurationSec = 120, Level = "basic", AgeBand = "adult", ReviewDueAt = new DateOnly(2027, 1, 1),
            CompletionPercent = 80, CompletionMinSec = 30, MinAppVersion = "2.0",
            Experiences = ["mental", "fizjo"], Tags = ["sen"], Persons = [new PersonRef("anna", "author")],
            Sources = [new SourceItem("z1", "Walker", "https://example.org", null)],
            FollowUps = [new FollowUpItem("exercise", SampleIds.Id1, "Zrób ćwiczenie", null, false)],
            RequiredQuizCodes = [SampleIds.SenQuiz1],
        });
        await SetStateAsync(fixture, versionId, VersionState.Published);
        return (contentId, versionId);
    }

    private static void ShouldBeCopyOf(StoredContentVersion copy, StoredContentVersion source)
    {
        copy.State.Should().Be(VersionState.Draft);
        copy.Title.Should().Be(source.Title);
        (copy.Summary, copy.DurationSec, copy.Level, copy.AgeBand, copy.ReviewDueAt)
            .Should().Be((source.Summary, source.DurationSec, source.Level, source.AgeBand, source.ReviewDueAt));
        (copy.CompletionPercent, copy.CompletionMinSec, copy.MinAppVersion)
            .Should().Be((source.CompletionPercent, source.CompletionMinSec, source.MinAppVersion));
        copy.BodyMarkdown.Should().Be(source.BodyMarkdown);
        copy.Experiences.Select(x => x.Code).Should().BeEquivalentTo(source.Experiences.Select(x => x.Code));
        copy.Tags.Select(x => x.Code).Should().BeEquivalentTo(source.Tags.Select(x => x.Code));
        copy.People.Select(x => (x.Code, x.Role, x.Order)).Should().BeEquivalentTo(source.People.Select(x => (x.Code, x.Role, x.Order)));
        copy.Sources.Select(x => (x.Code, x.Order, x.Text, x.Url, x.Doi)).Should().BeEquivalentTo(source.Sources.Select(x => (x.Code, x.Order, x.Text, x.Url, x.Doi)));
        copy.FollowUps.Select(x => (x.Kind, x.ExternalId, x.Label, x.Role, x.Order, x.RequiredForCompletion))
            .Should().BeEquivalentTo(source.FollowUps.Select(x => (x.Kind, x.ExternalId, x.Label, x.Role, x.Order, x.RequiredForCompletion)));
        copy.References.Select(x => (x.Kind, x.ExternalId, x.Code, x.Placement, x.Role, x.RequiredForCompletion))
            .Should().BeEquivalentTo(source.References.Select(x => (x.Kind, x.ExternalId, x.Code, x.Placement, x.Role, x.RequiredForCompletion)));
        copy.Media.Select(x => x.MediaId).Should().BeEquivalentTo(source.Media.Select(x => x.MediaId));
    }

    [Fact]
    public async Task From_a_version_in_the_same_language_copies_everything()
    {
        var (contentId, sourceId) = await ArrangeFullPublishedVersionAsync();

        var (copyId, _) = await CreateVersionAsync(_author, contentId, "pl", sourceId);

        var source = await LoadVersionAsync(fixture, sourceId);
        var copy = await LoadVersionAsync(fixture, copyId);
        ShouldBeCopyOf(copy, source);
        copy.VersionNo.Should().Be(2);
        copy.SourceVersionId.Should().BeNull();
        copy.References.Should().Contain(r => r.ExternalId == SampleIds.SenQuiz1Guid && r.RequiredForCompletion);
    }

    [Fact]
    public async Task From_a_version_in_another_language_creates_a_translation_even_with_missing_dictionary_codes()
    {
        var (contentId, sourceId) = await ArrangeFullPublishedVersionAsync(); // tag, osoba i pojęcie istnieją tylko po polsku

        var (translationId, rowVersion) = await CreateVersionAsync(_author, contentId, "en", sourceId);

        var source = await LoadVersionAsync(fixture, sourceId);
        var translation = await LoadVersionAsync(fixture, translationId);
        ShouldBeCopyOf(translation, source);
        translation.Language.Should().Be("en");
        translation.VersionNo.Should().Be(1);
        translation.SourceVersionId.Should().Be(sourceId);

        var response = await SaveAsync(_author, translationId, rowVersion, Command(translation.BodyMarkdown, "Good sleep") with
        {
            Tags = ["sen"], Sources = [new SourceItem("z1", "Walker", null, null)],
        });
        await response.ShouldBeValidationErrorAsync("unknown_tag", field: "tags[0]");
        await response.ShouldBeValidationErrorAsync("unknown_term", line: 3);
    }

    [Fact]
    public async Task A_copy_of_a_translation_in_the_same_language_stays_a_translation_of_the_same_source()
    {
        var (contentId, plId) = await ArrangeFullPublishedVersionAsync();
        var (en1, _) = await CreateVersionAsync(_author, contentId, "en", plId);
        await SetStateAsync(fixture, en1, VersionState.Published);

        var (en2, _) = await CreateVersionAsync(_author, contentId, "en", en1);

        (await LoadVersionAsync(fixture, en2)).SourceVersionId.Should().Be(plId);
    }

    [Fact]
    public async Task Get_content_lists_its_versions()
    {
        var (contentId, plId, rowVersion) = await CreateDraftAsync(_author);
        await SaveOkAsync(_author, plId, rowVersion, Command("Akapit.", "Sen dobry"));
        var (enId, _) = await CreateVersionAsync(_author, contentId, "en", plId);

        var json = await GetJsonAsync(_author, $"{Routes.Editorial.Contents}/{contentId}");

        json.GetProperty("id").GetGuid().Should().Be(contentId);
        json.TryGetProperty("slug", out _).Should().BeFalse();
        json.GetProperty("type").GetString().Should().Be("article");
        var versions = json.GetProperty("versions").EnumerateArray()
            .Select(v => (v.GetProperty("id").GetGuid(), v.GetProperty("language").GetString(), v.GetProperty("versionNo").GetInt32(),
                v.GetProperty("state").GetString(), v.GetProperty("title").GetString(), v.GetProperty("isStale").GetBoolean()))
            .ToList();
        versions.Should().BeEquivalentTo([(plId, "pl", 1, "draft", "Sen dobry", false), (enId, "en", 1, "draft", "Sen dobry", false)]);
        json.GetProperty("versions")[0].GetProperty("sourceVersionId").ValueKind.Should().BeOneOf(JsonValueKind.Null, JsonValueKind.String);

        await (await _author.GetAsync($"{Routes.Editorial.Contents}/{Guid.NewGuid()}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task The_content_list_is_cursor_paged_by_most_recently_updated()
    {
        var ids = new List<Guid>();
        foreach (var name in new[] { "a", "b", "c", "d", "e" })
            ids.Add(await CreateContentAsync(_author, name));
        var tie = DateTimeOffset.UtcNow.AddMinutes(5);
        var tied = new[] { ContentId.From(ids[1]), ContentId.From(ids[3]) };
        await fixture.WithTestDbAsync(db => db.Contents.Where(c => tied.Contains(c.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UpdatedAt, tie), Ct));

        var seen = new List<string>();
        string? cursor = null;
        var pages = 0;
        do
        {
            var url = $"{Routes.Editorial.Contents}?limit=2" + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}");
            var page = await GetJsonAsync(_author, url);
            seen.AddRange(page.GetProperty("items").EnumerateArray().Names());
            cursor = page.GetProperty("nextCursor").ValueKind == JsonValueKind.Null ? null : page.GetProperty("nextCursor").GetString();
            pages++;
        } while (cursor is not null && pages < 10);

        pages.Should().Be(3);
        seen.Should().HaveCount(5).And.OnlyHaveUniqueItems();
        seen.Take(2).Should().BeEquivalentTo(["b", "d"]);
        seen.Skip(2).Should().Equal("e", "c", "a");
    }

    [Fact]
    public async Task The_content_list_filters_by_query_language_and_state()
    {
        var (_, senPl, rowVersion) = await CreateDraftAsync(_author, "sen");
        await SaveOkAsync(_author, senPl, rowVersion, Command("Akapit.", "Jak dobrze spać"));
        await SetStateAsync(fixture, senPl, VersionState.Published);
        var (_, ruchEn, _) = await CreateDraftAsync(_author, "ruch", "en");
        await CreateContentAsync(_author, "zdrowy-sen");

        async Task<List<string>> Names(string query) => (await GetJsonAsync(_author, $"{Routes.Editorial.Contents}?" + query))
            .GetProperty("items").EnumerateArray().Names();

        (await Names("q=dobrze")).Should().BeEquivalentTo(["sen"]); // w tytule wersji
        (await Names("language=en")).Should().BeEquivalentTo(["ruch"]);
        (await Names("state=published")).Should().BeEquivalentTo(["sen"]);
        (await Names("state=draft&language=pl")).Should().BeEmpty();
        (await Names("state=draft")).Should().BeEquivalentTo(["ruch"]);
        _ = ruchEn;
    }

    [Fact]
    public async Task The_content_list_filters_by_type_and_experience()
    {
        var (_, sen, senRow) = await CreateDraftAsync(_author, "sen");
        await SaveOkAsync(_author, sen, senRow, Command("Akapit.") with { Experiences = ["mental", "fizjo"] });
        var (_, ruch, ruchRow) = await CreateDraftAsync(_author, "ruch");
        await SaveOkAsync(_author, ruch, ruchRow, Command("Akapit.") with { Experiences = ["fizjo"] });
        await CreateContentAsync(_author, "nagranie", "audio");

        async Task<List<string>> Names(string query) => (await GetJsonAsync(_author, $"{Routes.Editorial.Contents}?" + query))
            .GetProperty("items").EnumerateArray().Names();

        (await Names("type=audio")).Should().BeEquivalentTo(["nagranie"]);
        (await Names("experience=mental")).Should().BeEquivalentTo(["sen"]);
        (await Names("experience=fizjo&type=article")).Should().BeEquivalentTo(["sen", "ruch"]);
        (await Names("experience=fizjo&state=published")).Should().BeEmpty();
        await (await _author.GetAsync($"{Routes.Editorial.Contents}?type=podcast", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_parameter");
    }

    [Fact]
    public async Task The_content_list_shows_the_experiences_the_review_date_and_stale_translations()
    {
        var (contentId, pl, row) = await CreateDraftAsync(_author);
        await SaveOkAsync(_author, pl, row, Command("Akapit.") with { Experiences = ["mental", "fizjo"], ReviewDueAt = new DateOnly(2027, 5, 1) });
        await CreateVersionAsync(_author, contentId, "en", pl);
        await SetStateAsync(fixture, pl, VersionState.Published);
        var (newer, _) = await CreateVersionAsync(_author, contentId, "pl", pl);
        await SetStateAsync(fixture, pl, VersionState.Withdrawn); // one published version per language
        await SetStateAsync(fixture, newer, VersionState.Published);

        var versions = (await GetJsonAsync(_author, Routes.Editorial.Contents)).GetProperty("items")[0].GetProperty("versions").EnumerateArray()
            .ToDictionary(v => (v.GetProperty("language").GetString(), v.GetProperty("versionNo").GetInt32()));

        versions[("pl", 1)].GetProperty("experiences").EnumerateArray().Select(e => e.GetString()).Should().Equal("fizjo", "mental");
        versions[("pl", 1)].GetProperty("reviewDueAt").GetString().Should().Be("2027-05-01");
        versions[("en", 1)].GetProperty("isStale").GetBoolean().Should().BeTrue();
        versions[("pl", 2)].GetProperty("isStale").GetBoolean().Should().BeFalse();
    }

    [Theory]
    [InlineData("cursor=nie-kursor", "invalid_cursor")]
    [InlineData("cursor=eyJ4IjoxfQ", "invalid_cursor")] // {"x":1}
    [InlineData("state=gotowe", "invalid_parameter")]
    [InlineData("limit=0", "invalid_parameter")]
    public async Task Bad_list_parameters_are_400(string query, string code)
    {
        await (await _author.GetAsync($"{Routes.Editorial.Contents}?" + query, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, code);
    }

    [Fact]
    public async Task A_query_longer_than_200_characters_is_400()
    {
        await (await _author.GetAsync($"{Routes.Editorial.Contents}?q=" + new string('a', 201), Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_parameter");
        (await _author.GetAsync($"{Routes.Editorial.Contents}?q=" + new string('a', 200), Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task The_list_limit_is_at_most_50()
    {
        await fixture.WithTestDbAsync(async db =>
        {
            for (var i = 0; i < 55; i++)
                db.Seed<Content>(new { Type = ContentType.Article, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync(Ct);
        });

        var page = await GetJsonAsync(_author, $"{Routes.Editorial.Contents}?limit=50");
        page.GetProperty("items").GetArrayLength().Should().Be(50);
        await (await _author.GetAsync($"{Routes.Editorial.Contents}?limit=51", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_parameter");
        (await GetJsonAsync(_author, Routes.Editorial.Contents)).GetProperty("items").GetArrayLength().Should().Be(20);
    }

    [Fact]
    public async Task Soft_deleted_contents_are_not_listed()
    {
        await CreateContentAsync(_author, "sen");
        await AddContentAsync(fixture, "usuniety", deleted: true);

        var page = await GetJsonAsync(_author, Routes.Editorial.Contents);

        page.GetProperty("items").EnumerateArray().Names().Should().Equal("sen");
    }

    [Fact]
    public async Task A_duplicate_is_another_material_whose_first_draft_says_the_same_under_a_title_that_tells_them_apart()
    {
        var (contentId, versionId, rowVersion) = await CreateDraftAsync(_author);
        await SaveOkAsync(_author, versionId, rowVersion, Command("Kładź się o stałej porze.", "Sen"));
        await SetStateAsync(fixture, versionId, VersionState.Published);

        var response = await _author.PostAsync($"{Routes.Editorial.Versions}/{versionId}/duplicate", null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var (copyId, draftId) = (json.GetProperty("contentId").GetGuid(), json.GetProperty("versionId").GetGuid());
        copyId.Should().NotBe(contentId);
        response.Headers.Location!.ToString().Should().Be($"{Routes.Editorial.Versions}/{draftId}");
        var draft = await GetJsonAsync(_author, $"{Routes.Editorial.Versions}/{draftId}");
        draft.GetProperty("title").GetString().Should().Be("Sen (kopia)");
        draft.GetProperty("state").GetString().Should().Be("draft");
        draft.GetProperty("versionNo").GetInt32().Should().Be(1);
        draft.GetProperty("contentId").GetGuid().Should().Be(copyId);
        draft.GetProperty("bodyMarkdown").GetString().Should().Contain("Kładź się o stałej porze.");
        (await GetJsonAsync(_author, $"{Routes.Editorial.Versions}/{versionId}")).GetProperty("title").GetString().Should().Be("Sen");
    }

    [Fact]
    public async Task A_version_that_does_not_exist_cannot_be_duplicated()
    {
        var response = await _author.PostAsync($"{Routes.Editorial.Versions}/{Guid.NewGuid()}/duplicate", null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_deleted_material_waits_in_the_bin_until_somebody_restores_it()
    {
        using var admin = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));
        var (contentId, _, _) = await CreateDraftAsync(_author);
        (await admin.DeleteAsync($"{Routes.Editorial.Contents}/{contentId}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await ListedAsync(Routes.Editorial.Contents)).Should().BeEmpty();
        (await ListedAsync($"{Routes.Editorial.Contents}?deleted=true")).Should().Equal(contentId);
        var inBin = (await GetJsonAsync(_author, $"{Routes.Editorial.Contents}?deleted=true")).GetProperty("items")[0];
        inBin.GetProperty("versions").GetArrayLength().Should().Be(1, "the bin says what was deleted");
        (await GetJsonAsync(_author, $"{Routes.Editorial.Contents}/counts")).GetProperty("deleted").GetInt32().Should().Be(1);

        (await admin.PostAsync($"{Routes.Editorial.Contents}/{contentId}/restore", null, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await ListedAsync(Routes.Editorial.Contents)).Should().Equal(contentId);
        (await ListedAsync($"{Routes.Editorial.Contents}?deleted=true")).Should().BeEmpty();
        (await admin.PostAsync($"{Routes.Editorial.Contents}/{contentId}/restore", null, Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_remark_is_kept_in_the_log_of_the_version_and_its_state_stays()
    {
        var (_, versionId, _) = await CreateDraftAsync(_author);

        (await VersionWorkflow.PostAsync(_author, versionId, Routes.Editorial.VersionActions.Comment, "Zerknij na wstęp.")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await VersionWorkflow.PostAsync(_author, versionId, Routes.Editorial.VersionActions.Comment)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var log = (await GetJsonAsync(_author, $"{Routes.Editorial.Versions}/{versionId}/workflow-log")).GetProperty("items");
        var last = log[log.GetArrayLength() - 1];
        (last.GetProperty("fromState").GetString(), last.GetProperty("toState").GetString(), last.GetProperty("comment").GetString()).Should().Be(("draft", "draft", "Zerknij na wstęp."));
        (await GetJsonAsync(_author, $"{Routes.Editorial.Versions}/{versionId}")).GetProperty("state").GetString().Should().Be("draft");
    }

    private async Task<List<Guid>> ListedAsync(string url)
        => [.. (await GetJsonAsync(_author, url)).GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid())];
}
