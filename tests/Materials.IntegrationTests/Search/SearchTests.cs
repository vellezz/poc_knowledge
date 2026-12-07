using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Materials.Application.Features.ContentVersions.SaveVersion;
using Materials.Application.Features.CourseVersions.SaveCourseVersion;
using Materials.Application.Features.Search.RefreshSearchDocument;
using Materials.Contracts;
using Materials.Domain.Common;
using Materials.Infrastructure.Search;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Materials.IntegrationTests.Catalog.AdminApi;
using static Materials.IntegrationTests.Catalog.CourseApi;
using static Materials.IntegrationTests.Reader.ReaderApi;
using static Materials.IntegrationTests.Search.SearchApi;

namespace Materials.IntegrationTests.Search;

[Collection("app")]
public class SearchTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));
    private readonly HttpClient _reader = fixture.Reader();
    private readonly List<WebApplicationFactory<Program>> _hosts = [];

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public async ValueTask DisposeAsync()
    {
        _operator.Dispose();
        _reader.Dispose();
        foreach (var host in _hosts)
            await host.DisposeAsync();
    }

    private async Task<(Guid ContentId, Guid VersionId)> PublishIndexedAsync(
        string slug, SaveVersionInput command, string language = "pl", string type = "article")
    {
        var published = await PublishAsync(_operator, slug, command, language, type);
        await IndexPendingAsync();
        return published;
    }

    private Task<int> IndexPendingAsync() => fixture.IndexPendingAsync();

    private WebApplicationFactory<Program> Host(WebApplicationFactory<Program> host)
    {
        _hosts.Add(host);
        return host;
    }

    [Theory]
    [InlineData("zolw", "Żółw błotny żyje w Polsce.")]
    [InlineData("zółw", "Żółw błotny żyje w Polsce.")]
    [InlineData("bezsenosc", "Bezsenność bywa uciążliwa.")]
    [InlineData("bezsen", "Bezsenność bywa uciążliwa.")]
    [InlineData("bezsenosci", "Bezsenność bywa uciążliwa.")]
    [InlineData("zolw", "Pływający ŻÓŁW na zdjęciu.")]
    public async Task Search_ignores_diacritics_tolerates_typos_and_matches_prefixes(string q, string body)
    {
        await PublishIndexedAsync("trafiony", Body("Materiał", body));
        await PublishIndexedAsync("inny", Body("Materiał", "Zupełnie inny tekst o kotach."));

        (await _reader.SearchSlugsAsync(q)).Should().Equal("trafiony");
    }

    public static TheoryData<string, string> InflectionPairs => new()
    {
        { "snu", "sen" }, { "psa", "pies" }, { "ręce", "ręka" }, { "dzieci", "dziecko" }, { "ludzie", "człowiek" },
        { "lekarzem", "lekarz" }, { "ćwiczeń", "ćwiczenie" }, { "bólu", "ból" }, { "stresem", "stres" },
        { "bezsennością", "bezsenność" },
    };

    [Theory]
    [MemberData(nameof(InflectionPairs))]
    public async Task Inflected_query_finds_the_base_form_in_the_body(string query, string bodyForm)
    {
        await PublishIndexedAsync("trafiony", Body("Materiał", $"Tutaj jest słowo {bodyForm} w treści."));
        await PublishIndexedAsync("inny", Body("Materiał", "Zupełnie inny tekst o kotach."));

        (await _reader.SearchSlugsAsync(query)).Should().Equal("trafiony");
    }

    [Theory]
    [MemberData(nameof(InflectionPairs))]
    public async Task Base_form_query_finds_the_inflected_form_in_the_body(string bodyForm, string query)
    {
        await PublishIndexedAsync("trafiony", Body("Materiał", $"Tutaj jest słowo {bodyForm} w treści."));
        await PublishIndexedAsync("inny", Body("Materiał", "Zupełnie inny tekst o kotach."));

        (await _reader.SearchSlugsAsync(query)).Should().Equal("trafiony");
    }

    [Fact]
    public async Task Inflected_query_highlights_the_base_form_in_the_snippet()
    {
        await PublishIndexedAsync("pies", Body("Opieka", "Codzienny spacer to podstawa. Twój pies potrzebuje ruchu."));

        var item = (await _reader.SearchOkAsync("psa")).Items().Single();

        item.GetProperty("snippet").GetString().Should().Contain("<em>pies</em>");
    }

    [Fact]
    public async Task Base_form_query_highlights_the_inflected_form_in_the_snippet()
    {
        await PublishIndexedAsync("psa", Body("Opieka", "Codzienny spacer to podstawa. Wyprowadź psa rano."));

        var item = (await _reader.SearchOkAsync("pies")).Items().Single();

        item.GetProperty("snippet").GetString().Should().Contain("<em>psa</em>");
    }

    [Theory]
    [InlineData("bóle głowy")]
    [InlineData("ból gło")]
    [InlineData("bólu głowy")]
    public async Task Multi_word_query_with_inflected_or_unfinished_words_finds_the_phrase(string q)
    {
        await PublishIndexedAsync("glowa", Body("Materiał", "Ból głowy po nieprzespanej nocy."));
        await PublishIndexedAsync("inny", Body("Materiał", "Zupełnie inny tekst o kotach."));

        (await _reader.SearchSlugsAsync(q)).Should().Equal("glowa");
    }

    [Fact]
    public async Task English_content_is_indexed_and_found_without_lemma_fields()
    {
        var (en, _) = await PublishIndexedAsync("sleep", Body("Sleep hygiene", "Good habits help you fall asleep."), "en");
        var (pl, _) = await PublishIndexedAsync("sen", Body("Higiena snu", "Dobre nawyki pomagają zasnąć."), "pl");

        using var english = fixture.Reader(language: "en");
        (await english.SearchSlugsAsync("habits")).Should().Equal("sleep");
        (await english.SearchSlugsAsync("hygien")).Should().Equal("sleep");

        var enDocument = (await fixture.EngineDocumentAsync("en", en))!.Value;
        enDocument.TryGetProperty("titleLemmas", out _).Should().BeFalse();
        enDocument.TryGetProperty("bodyLemmas", out _).Should().BeFalse();
        var plDocument = (await fixture.EngineDocumentAsync("pl", pl))!.Value;
        plDocument.GetProperty("titleLemmas").GetString().Should().Contain("sen");
        plDocument.GetProperty("bodyLemmas").GetString().Should().Contain("nawyk");
        plDocument.GetProperty("bodyFolded").GetString().Should().Be("dobre nawyki pomagaja zasnac.");
        enDocument.GetProperty("titleFolded").GetString().Should().Be("sleep hygiene");
    }

    [Fact]
    public async Task Index_document_contains_only_the_search_fields()
    {
        await PutTagAsync(_operator, "sen", "pl", "Sen i odpoczynek");
        await PutTagAsync(_operator, "stres", "en", "Stress"); // bez nazwy po polsku: pomijany
        await PutTagAsync(_operator, "stres", "pl", "Stres");
        var command = Body("Dobry sen", "Treść o śnie.", ["mental", "fizjo"], ["sen", "stres"], "basic", "adult")
            with { Summary = "Krótko o śnie" };
        var (id, _) = await PublishIndexedAsync("dobry-sen", command, type: "audio");

        var doc = (await fixture.EngineDocumentAsync("pl", id))!.Value;

        doc.GetProperty("id").GetString().Should().Be(id.ToString());
        doc.GetProperty("kind").GetString().Should().Be("content");
        doc.GetProperty("language").GetString().Should().Be("pl");
        doc.GetProperty("slug").GetString().Should().Be("dobry-sen");
        doc.GetProperty("type").GetString().Should().Be("audio");
        doc.GetProperty("title").GetString().Should().Be("Dobry sen");
        doc.GetProperty("summary").GetString().Should().Be("Krótko o śnie");
        doc.GetProperty("bodyText").GetString().Should().Be("Treść o śnie.");
        doc.GetProperty("tagNames").EnumerateArray().Select(t => t.GetString()).Should().BeEquivalentTo(["Sen i odpoczynek", "Stres"]);
        doc.GetProperty("tagCodes").EnumerateArray().Select(t => t.GetString()).Should().BeEquivalentTo(["sen", "stres"]);
        doc.GetProperty("experiences").EnumerateArray().Select(t => t.GetString()).Should().BeEquivalentTo(["mental", "fizjo"]);
        doc.GetProperty("level").GetString().Should().Be("basic");
        doc.GetProperty("ageBand").GetString().Should().Be("adult");
        doc.GetProperty("publishedAt").GetInt64().Should().BeCloseTo(DateTimeOffset.UtcNow.ToUnixTimeSeconds(), 120);
        doc.ToString().Should().NotContain("markdown").And.NotContain("versionId");
    }

    [Fact]
    public async Task Index_settings_are_applied_per_language()
    {
        await PublishIndexedAsync("sen", Body("Sen", "Treść."));

        var settings = await fixture.EngineSettingsAsync("pl");

        settings.GetProperty("searchableAttributes").EnumerateArray().Select(a => a.GetString()).Take(2)
            .Should().Equal("title", "titleLemmas");
        settings.GetProperty("searchableAttributes").EnumerateArray().Select(a => a.GetString())
            .Should().Equal("title", "titleLemmas", "titleFolded", "summary", "tagNames", "moduleTitles", "bodyText", "bodyLemmas", "bodyFolded");
        settings.GetProperty("filterableAttributes").EnumerateArray().Select(a => a.GetString())
            .Should().BeEquivalentTo(["experiences", "kind", "type", "tagCodes", "level", "ageBand"]);
    }

    [Fact]
    public async Task Changed_index_settings_are_restored_by_a_new_deployment()
    {
        await PublishIndexedAsync("sen", Body("Sen", "Treść o melatoninie."));
        await fixture.EngineChangeAsync(HttpMethod.Patch, $"/indexes/{fixture.IndexPrefix}pl/settings",
            """{"searchableAttributes":["title"],"filterableAttributes":["type"]}""");

        var host = Host(fixture.WithServices(_ => { }));
        using var reader = fixture.CreateClient(TestIdentity.Reader("czytelnik-1", "mental", "pl"), host);
        (await reader.SearchSlugsAsync("melatoninie")).Should().Equal("sen");

        var settings = await fixture.EngineSettingsAsync("pl");
        settings.GetProperty("searchableAttributes").EnumerateArray().Select(a => a.GetString()).Should().Contain("bodyText");
        settings.GetProperty("filterableAttributes").EnumerateArray().Select(a => a.GetString()).Should().Contain("experiences");
    }

    [Fact]
    public async Task Title_hit_ranks_before_a_body_only_hit()
    {
        await PublishIndexedAsync("w-tresci", Body("Hormony", "Melatonina reguluje rytm dobowy."));
        await PublishIndexedAsync("w-tytule", Body("Melatonina", "Hormon wydzielany wieczorem."));

        (await _reader.SearchSlugsAsync("melatonina")).Should().Equal("w-tytule", "w-tresci");
    }

    [Fact]
    public async Task Snippet_highlights_the_match_and_contains_no_markup_or_codes()
    {
        const string body = """
            ## Bezsenność u dorosłych {#s1}

            :::callout{#c1 variant=warning title="Uwaga"}
            Jeśli bezsenność trwa ponad trzy tygodnie, porozmawiaj z lekarzem.
            :::

            :::video{#v1 media=57E8Ajp3mbYxokJpIaVtv0 title="Film o śnie"}
            :::
            """;
        await PublishIndexedAsync("bezsennosc", Body("Kiedy do lekarza", body));

        var snippet = (await _reader.SearchOkAsync("tygodnie")).Items().Single().GetProperty("snippet").GetString();

        snippet.Should().Contain("<em>tygodnie</em>");
        snippet.Should().NotContain(":::").And.NotContain("{#").And.NotContain("57E8Ajp3mbYxokJpIaVtv0")
            .And.NotContain("callout").And.NotContain("media=");
    }

    [Fact]
    public async Task Snippet_escapes_html_characters_from_the_text()
    {
        await PublishIndexedAsync("znaki", Body("Tom & Jerry <b>", "Koty & psy: 2 < 3, a melatonina > sen & spokój. Wyprowadź psa."));

        foreach (var (q, word) in new[] { ("melatonina", "melatonina"), ("pies", "psy") })
        {
            var item = (await _reader.SearchOkAsync(q)).Items().Single();
            var snippet = item.GetProperty("snippet").GetString()!;

            snippet.Should().Contain($"<em>{word}</em>").And.Contain("&amp;").And.Contain("&lt;").And.Contain("&gt;");
            snippet.Replace("<em>", "").Replace("</em>", "").Should().NotContain("<").And.NotContain(">");
            item.GetProperty("content").GetProperty("title").GetString().Should().Be("Tom & Jerry <b>");
        }
    }

    [Fact]
    public async Task Title_only_hit_has_no_snippet_and_full_summary()
    {
        await PublishIndexedAsync("tytul", Body("Melatonina", "Hormon wydzielany wieczorem.", tags: []));

        var item = (await _reader.SearchOkAsync("melatonina")).Items().Single();

        item.TryGetProperty("snippet", out _).Should().BeFalse();
        item.GetProperty("kind").GetString().Should().Be("content");
        item.TryGetProperty("course", out _).Should().BeFalse();
        var content = item.GetProperty("content");
        content.GetProperty("slug").GetString().Should().Be("tytul");
        content.GetProperty("title").GetString().Should().Be("Melatonina");
        content.GetProperty("language").GetString().Should().Be("pl");
        content.GetProperty("type").GetString().Should().Be("article");
    }

    [Fact]
    public async Task Suggest_returns_at_most_five_titles_with_a_word_starting_with_the_prefix()
    {
        string[] titles = ["Bezsenność u dzieci", "Bezpieczny sen", "Sen bez ekranów", "Bezdech senny", "Bezruch i zdrowie",
            "Bezsilność wieczorem", "Bezludna wyspa"];
        for (var i = 0; i < titles.Length; i++)
            await PublishAsync(_operator, $"bez-{i}", Body(titles[i], "Treść."));
        await PublishAsync(_operator, "kawa", Body("Kawa po południu", "Treść o czymś bez znaczenia."));
        await IndexPendingAsync();

        var suggestions = await _reader.SuggestOkAsync("bez");

        suggestions.Should().HaveCount(5);
        foreach (var suggestion in suggestions)
        {
            suggestion.GetProperty("slug").GetString().Should().StartWith("bez-");
            suggestion.GetProperty("title").GetString()!.Split(' ')
                .Should().Contain(w => w.StartsWith("bez", StringComparison.OrdinalIgnoreCase));
            suggestion.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo(["kind", "slug", "title"]);
        }
    }

    [Fact]
    public async Task Suggest_matches_inflected_titles_and_respects_visibility()
    {
        await PublishIndexedAsync("psy", Body("Spacer z psem", "Treść."));
        await PublishIndexedAsync("fizjo-psy", Body("Pies w domu", "Treść.", ["fizjo"]));

        (await _reader.SuggestOkAsync("pies")).Select(s => s.GetProperty("slug").GetString()).Should().Equal("psy");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Suggest_rejects_an_empty_query(string q)
    {
        var response = await _reader.GetAsync($"{Routes.Catalog.Suggest}?q={Uri.EscapeDataString(q)}", Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_query");
    }

    [Fact]
    public async Task Results_never_contain_contents_of_another_experience()
    {
        await PublishIndexedAsync("mental", Body("Melatonina", "Treść.", ["mental"]));
        await PublishIndexedAsync("fizjo", Body("Melatonina", "Treść.", ["fizjo"]));

        (await _reader.SearchSlugsAsync("melatonina")).Should().Equal("mental");
        using var fizjo = fixture.Reader("fizjo");
        (await fizjo.SearchSlugsAsync("melatonina")).Should().Equal("fizjo");
    }

    [Fact]
    public async Task Experience_comes_only_from_the_experience_parameter()
    {
        await PublishIndexedAsync("fizjo", Body("Melatonina", "Treść.", ["fizjo"]));

        (await _reader.SearchSlugsAsync("melatonina", "experiences=fizjo")).Should().BeEmpty();
        using var fizjo = fixture.Reader(experience: "fizjo");
        (await fizjo.SearchSlugsAsync("melatonina")).Should().Equal("fizjo");
    }

    [Fact]
    public async Task English_reader_does_not_get_polish_only_contents()
    {
        await PublishIndexedAsync("tylko-pl", Body("Melatonina", "Melatonina i sen.", ["mental"]));

        using var english = fixture.Reader(language: "en");
        (await english.SearchSlugsAsync("melatonina")).Should().BeEmpty();
        (await english.SuggestOkAsync("melatonina")).Should().BeEmpty();
    }

    [Fact]
    public async Task Withdrawn_content_disappears_after_dispatch()
    {
        var (_, versionId) = await PublishIndexedAsync("wycofany", Body("Melatonina", "Treść."));
        (await _reader.SearchSlugsAsync("melatonina")).Should().Equal("wycofany");

        await WithdrawAsync(_operator, versionId);
        await IndexPendingAsync();

        (await _reader.SearchSlugsAsync("melatonina")).Should().BeEmpty();
        (await fixture.EngineDocumentAsync("pl", (await IdOfAsync("wycofany")))).Should().BeNull();
    }

    [Fact]
    public async Task Deleted_content_disappears_after_dispatch()
    {
        var (contentId, _) = await PublishIndexedAsync("usuniety", Body("Melatonina", "Treść."));

        await DeleteContentAsync(_operator, contentId);
        await IndexPendingAsync();

        (await _reader.SearchSlugsAsync("melatonina")).Should().BeEmpty();
        (await fixture.EngineDocumentAsync("pl", contentId)).Should().BeNull();
    }

    private async Task<(Guid CourseId, Guid VersionId)> PublishCourseIndexedAsync(
        string slug, string title, string body, string experience = "mental", string? summary = null, params string[] moduleTitles)
    {
        var lesson = await PublishedContentAsync(_operator, $"lekcja-{slug}");
        var (courseId, versionId, rowVersion) = await CreateCourseDraftAsync(_operator, slug);
        CourseModuleItem[] modules = [Module(moduleTitles.FirstOrDefault() ?? "Moduł", lesson)];
        for (var i = 1; i < moduleTitles.Length; i++)
            modules = [.. modules, Module(moduleTitles[i], await PublishedContentAsync(_operator, $"lekcja-{slug}-{i}"))];
        await SaveCourseOkAsync(_operator, versionId, rowVersion, CourseCommand(title, modules) with
        {
            Summary = summary, BodyMarkdown = body, Experiences = [experience],
        });
        await CourseThroughAsync(_operator, versionId);
        await IndexPendingAsync();
        return (courseId, versionId);
    }

    [Fact]
    public async Task A_published_course_is_found_next_to_contents_and_the_hit_tells_its_kind()
    {
        await PublishIndexedAsync("artykul", Body("Melatonina w artykule", "Treść."));
        var (courseId, versionId) = await PublishCourseIndexedAsync("kurs", "Kurs o melatoninie", "W kursie poznasz rytm dobowy.", summary: "Krótko o kursie");

        var items = (await _reader.SearchOkAsync("melatonina")).Items();
        items.Select(i => i.GetProperty("kind").GetString()).Should().BeEquivalentTo("content", "course");
        var hit = items.Single(i => i.GetProperty("kind").GetString() == "course");
        hit.TryGetProperty("content", out _).Should().BeFalse();
        var course = hit.GetProperty("course");
        (course.GetProperty("id").GetGuid(), course.GetProperty("courseVersionId").GetGuid()).Should().Be((courseId, versionId));
        (course.GetProperty("slug").GetString(), course.GetProperty("title").GetString(), course.GetProperty("lessonCount").GetInt32())
            .Should().Be(("kurs", "Kurs o melatoninie", 1));

        var byBody = (await _reader.SearchOkAsync("dobowy")).Items().Single();
        byBody.GetProperty("course").GetProperty("slug").GetString().Should().Be("kurs");
        byBody.GetProperty("snippet").GetString().Should().Contain("<em>dobowy</em>");

        var doc = (await fixture.EngineDocumentAsync("pl", courseId))!.Value;
        (doc.GetProperty("id").GetString(), doc.GetProperty("kind").GetString(), doc.GetProperty("slug").GetString())
            .Should().Be((courseId.ToString(), "course", "kurs"));
        (doc.GetProperty("title").GetString(), doc.GetProperty("summary").GetString(), doc.GetProperty("bodyText").GetString())
            .Should().Be(("Kurs o melatoninie", "Krótko o kursie", "W kursie poznasz rytm dobowy."));
        doc.TryGetProperty("type", out _).Should().BeFalse("typ ma tylko materiał");
    }

    [Fact]
    public async Task A_course_is_found_by_the_title_of_one_of_its_modules_and_a_content_document_has_no_module_titles()
    {
        var (contentId, _) = await PublishIndexedAsync("artykul", Body("Artykuł", "Treść."));
        var (courseId, _) = await PublishCourseIndexedAsync("kurs", "Kurs", "Wstęp.", moduleTitles: ["Higiena snu", "Oddech przed zaśnięciem"]);

        (await _reader.SearchSlugsAsync("higiena")).Should().Equal("kurs");
        (await _reader.SearchSlugsAsync("oddech")).Should().Equal("kurs");

        var doc = (await fixture.EngineDocumentAsync("pl", courseId))!.Value;
        doc.GetProperty("moduleTitles").EnumerateArray().Select(t => t.GetString()).Should().Equal("Higiena snu", "Oddech przed zaśnięciem");
        (await fixture.EngineDocumentAsync("pl", contentId))!.Value.TryGetProperty("moduleTitles", out _).Should().BeFalse("tytuły modułów ma tylko kurs");
    }

    [Fact]
    public async Task The_kind_filter_narrows_to_contents_or_courses_and_a_type_filter_leaves_only_contents()
    {
        await PublishIndexedAsync("artykul", Body("Melatonina w artykule", "Treść."));
        await PublishCourseIndexedAsync("kurs", "Kurs o melatoninie", "Wstęp.");

        (await _reader.SearchSlugsAsync("melatonina")).Should().BeEquivalentTo("artykul", "kurs");
        (await _reader.SearchSlugsAsync("melatonina", "kind=course")).Should().Equal("kurs");
        (await _reader.SearchSlugsAsync("melatonina", "kind=content")).Should().Equal("artykul");
        (await _reader.SearchSlugsAsync("melatonina", "type=article")).Should().Equal("artykul");
        (await _reader.SearchSlugsAsync("melatonina", "kind=course&type=article")).Should().BeEmpty();
    }

    [Fact]
    public async Task A_course_is_suggested_with_its_kind_and_only_in_its_experience()
    {
        await PublishCourseIndexedAsync("kurs", "Kurs o melatoninie", "Wstęp.");
        await PublishCourseIndexedAsync("kurs-fizjo", "Kurs o melatoninie dla fizjo", "Wstęp.", "fizjo");

        (await _reader.SearchSlugsAsync("melatoninie")).Should().Equal("kurs");
        (await _reader.SuggestOkAsync("kurs")).Select(s => (s.GetProperty("kind").GetString(), s.GetProperty("slug").GetString()))
            .Should().Equal(("course", "kurs"));
    }

    [Fact]
    public async Task A_withdrawn_or_deleted_course_disappears_after_dispatch()
    {
        var (withdrawnId, withdrawnVersion) = await PublishCourseIndexedAsync("wycofany", "Kurs o melatoninie", "Wstęp.");
        var (deletedId, _) = await PublishCourseIndexedAsync("usuniety", "Drugi kurs o melatoninie", "Wstęp.");
        (await _reader.SearchSlugsAsync("melatoninie")).Should().BeEquivalentTo("wycofany", "usuniety");

        await CourseTransitionOkAsync(_operator, withdrawnVersion, "withdrawn");
        (await _operator.DeleteAsync($"{Routes.Editorial.Courses}/{deletedId}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await IndexPendingAsync();

        (await _reader.SearchSlugsAsync("melatoninie")).Should().BeEmpty();
        (await fixture.EngineDocumentAsync("pl", withdrawnId)).Should().BeNull();
        (await fixture.EngineDocumentAsync("pl", deletedId)).Should().BeNull();
    }

    [Fact]
    public async Task Reindex_restores_courses_together_with_contents()
    {
        await PublishIndexedAsync("artykul", Body("Melatonina w artykule", "Treść."));
        await PublishCourseIndexedAsync("kurs", "Kurs o melatoninie", "Wstęp.");
        await fixture.ClearSearchAsync();
        (await _reader.SearchSlugsAsync("melatonina")).Should().BeEmpty();

        var response = await _operator.PostAsync($"{Routes.Editorial.Reindex}?language=pl", null, Ct);

        (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("indexed").GetInt32().Should().Be(3, "artykuł, materiał lekcji i kurs");
        (await _reader.SearchSlugsAsync("melatonina")).Should().BeEquivalentTo("artykul", "kurs");
    }

    [Fact]
    public async Task Stale_index_entries_never_leak_withdrawn_or_deleted_contents()
    {
        var (_, withdrawn) = await PublishIndexedAsync("wycofany", Body("Melatonina", "Treść."));
        var (deleted, _) = await PublishIndexedAsync("usuniety", Body("Melatonina", "Treść."));
        await PublishIndexedAsync("widoczny", Body("Melatonina", "Treść."));

        await WithdrawAsync(_operator, withdrawn);
        await DeleteContentAsync(_operator, deleted);

        (await _reader.SearchSlugsAsync("melatonina")).Should().Equal("widoczny");
        (await _reader.SuggestOkAsync("melatonina")).Select(s => s.GetProperty("slug").GetString()).Should().Equal("widoczny");
        (await fixture.EngineDocumentAsync("pl", deleted)).Should().NotBeNull("indeks jest nieaktualny do czasu dostarczenia zdarzeń");
    }

    [Fact]
    public async Task Republishing_replaces_the_document()
    {
        var (contentId, _) = await PublishIndexedAsync("sen", Body("Stary tytuł melatonina", "Treść."));

        await PublishVersionAsync(_operator, contentId, Body("Nowy tytuł melatonina", "Treść."));
        await IndexPendingAsync();

        var items = (await _reader.SearchOkAsync("melatonina")).Items();
        items.Should().ContainSingle();
        items[0].GetProperty("content").GetProperty("title").GetString().Should().Be("Nowy tytuł melatonina");
        (await _reader.SearchSlugsAsync("stary")).Should().BeEmpty();
    }

    [Fact]
    public async Task New_version_without_the_readers_experience_removes_it_from_that_readers_results()
    {
        var (contentId, _) = await PublishIndexedAsync("sen", Body("Melatonina", "Treść.", ["mental", "fizjo"]));

        await PublishVersionAsync(_operator, contentId, Body("Melatonina", "Treść.", ["fizjo"]));
        await IndexPendingAsync();

        (await _reader.SearchSlugsAsync("melatonina")).Should().BeEmpty();
        using var fizjo = fixture.Reader("fizjo");
        (await fizjo.SearchSlugsAsync("melatonina")).Should().Equal("sen");
        var doc = (await fixture.EngineDocumentAsync("pl", contentId))!.Value;
        doc.GetProperty("experiences").EnumerateArray().Select(e => e.GetString()).Should().Equal("fizjo");
    }

    [Fact]
    public async Task Refreshing_a_document_reconciles_current_state_however_often_and_in_whatever_order_it_comes()
    {
        var (contentId, versionId) = await PublishIndexedAsync("sen", Body("Melatonina", "Treść."));

        (await fixture.SendAsSystemAsync(new RefreshSearchDocumentCommand(contentId, Lang("pl")))).IsSuccess.Should().BeTrue();
        (await fixture.SendAsSystemAsync(new RefreshSearchDocumentCommand(contentId, Lang("pl")))).IsSuccess.Should().BeTrue();
        (await _reader.SearchSlugsAsync("melatonina")).Should().Equal("sen");

        await WithdrawAsync(_operator, versionId);
        (await fixture.SendAsSystemAsync(new RefreshSearchDocumentCommand(contentId, Lang("pl")))).IsSuccess.Should().BeTrue();
        (await fixture.EngineDocumentAsync("pl", contentId)).Should().BeNull();

        (await fixture.SendAsSystemAsync(new RefreshSearchDocumentCommand(Guid.NewGuid(), Lang("en")))).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Filters_narrow_the_results()
    {
        await PutTagAsync(_operator, "sen", "pl", "Sen");
        await PutTagAsync(_operator, "stres", "pl", "Stres");
        await PublishIndexedAsync("artykul", Body("Melatonina A", "Treść.", tags: ["sen"], level: "basic", ageBand: "adult"));
        await PublishIndexedAsync("audio", Body("Melatonina B", "Treść.", tags: ["stres"], level: "advanced", ageBand: "teen"), type: "audio");

        (await _reader.SearchSlugsAsync("melatonina", "type=audio")).Should().Equal("audio");
        (await _reader.SearchSlugsAsync("melatonina", "tag=sen")).Should().Equal("artykul");
        (await _reader.SearchSlugsAsync("melatonina", "level=advanced")).Should().Equal("audio");
        (await _reader.SearchSlugsAsync("melatonina", "ageBand=adult")).Should().Equal("artykul");
        (await _reader.SearchSlugsAsync("melatonina", "type=article&tag=sen&level=basic&ageBand=adult")).Should().Equal("artykul");
        (await _reader.SearchSlugsAsync("melatonina", "tag=stres&level=basic")).Should().BeEmpty();
    }

    [Theory]
    [InlineData("level=a%22b")]
    [InlineData("level=basic%22%20OR%20experiences%20%3D%20%22fizjo")]
    [InlineData("ageBand=a%5Cb")]
    public async Task Filter_values_are_literals_and_cannot_change_the_filter(string filter)
    {
        await PublishIndexedAsync("fizjo", Body("Melatonina", "Treść.", ["fizjo"]));

        (await _reader.SearchSlugsAsync("melatonina", filter)).Should().BeEmpty();
    }

    [Fact]
    public async Task Tag_filter_uses_the_code_not_the_name()
    {
        await PutTagAsync(_operator, "sen", "pl", "Sen i odpoczynek");
        await PublishIndexedAsync("sen", Body("Melatonina", "Treść.", tags: ["sen"]));

        (await _reader.SearchSlugsAsync("melatonina", "tag=sen")).Should().Equal("sen");
        (await _reader.SearchSlugsAsync("odpoczynek")).Should().Equal("sen");
        (await _reader.SearchSlugsAsync("melatonina", "tag=odpoczynek")).Should().BeEmpty();
    }

    [Theory]
    [InlineData("tag=Sen%20i%20odpoczynek")]
    [InlineData("tag=sen%22%20OR%20experiences%20%3D%20%22fizjo")]
    [InlineData("tag=%27%3A")]
    public async Task A_tag_filter_that_is_not_a_code_is_refused(string filter)
        => await (await _reader.GetAsync($"{Routes.Catalog.Search}?q=melatonina&{filter}", Ct)).ShouldBeValidationErrorAsync("invalid_value", field: "tag");

    [Fact]
    public async Task Results_are_paged_with_a_cursor_without_repeats()
    {
        for (var i = 0; i < 25; i++)
            await PublishAsync(_operator, $"m-{i:00}", Body($"Melatonina {i:00}", "Treść."));
        await IndexPendingAsync();

        var pages = await _reader.WalkAsync($"{Routes.Catalog.Search}?q=melatoniny&limit=10");

        pages.Select(p => p.Count).Should().Equal(10, 10, 5);
        pages.SelectMany(p => p).Select(i => i.GetProperty("content").GetProperty("slug").GetString())
            .Should().OnlyHaveUniqueItems().And.HaveCount(25);
    }

    [Fact]
    public async Task Default_limit_is_twenty()
    {
        for (var i = 0; i < 21; i++)
            await PublishAsync(_operator, $"m-{i:00}", Body($"Melatonina {i:00}", "Treść."));
        await IndexPendingAsync();

        var page = await _reader.SearchOkAsync("melatonina");

        page.Items().Should().HaveCount(20);
        page.NextCursor().Should().NotBeNull();
        (await _reader.SearchOkAsync("melatonina", "limit=50")).Items().Should().HaveCount(21);
    }

    [Theory]
    [InlineData("q=", "invalid_query")]
    [InlineData("q=%20%20", "invalid_query")]
    [InlineData("", "invalid_query")]
    [InlineData("q=sen&limit=0", "invalid_parameter")]
    [InlineData("q=sen&limit=51", "invalid_parameter")]
    [InlineData("q=sen&type=podcast", "invalid_parameter")]
    [InlineData("q=sen&type=lesson", "invalid_parameter")]
    [InlineData("q=sen&type=course", "invalid_parameter")]
    [InlineData("q=sen&kind=lesson", "invalid_parameter")]
    [InlineData("q=sen&cursor=xyz", "invalid_cursor")]
    [InlineData("q=sen&cursor=eyJrIjoibmV3ZXN0fDEyMyIsImlkIjoiMDAwMDAwMDAtMDAwMC0wMDAwLTAwMDAtMDAwMDAwMDAwMDAwIn0", "invalid_cursor")]
    public async Task Bad_parameters_are_400(string query, string code)
    {
        var response = await _reader.GetAsync($"{Routes.Catalog.Search}?{query}", Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, code);
    }

    [Fact]
    public async Task Query_longer_than_200_characters_is_400()
    {
        var response = await _reader.GetAsync($"{Routes.Catalog.Search}?q={new string('a', 201)}", Ct);
        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_query");

        var padded = await _reader.GetAsync($"{Routes.Catalog.Search}?q={Uri.EscapeDataString("  " + new string('a', 200) + "  ")}", Ct);
        padded.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("\"")]
    [InlineData("'")]
    [InlineData(":")]
    [InlineData("\"sen")]
    [InlineData("sen\" OR \"")]
    [InlineData("mel'a:to")]
    [InlineData("-melatonina")]
    [InlineData("\"\"")]
    public async Task Special_characters_in_the_query_are_400_or_an_ordinary_result(string q)
    {
        await PublishIndexedAsync("sen", Body("Melatonina", "Treść o śnie."));
        await PublishIndexedAsync("fizjo", Body("Melatonina", "Treść o śnie.", ["fizjo"]));

        foreach (var url in new[] { $"{Routes.Catalog.Search}?q=", $"{Routes.Catalog.Suggest}?q=" })
        {
            var response = await _reader.GetAsync(url + Uri.EscapeDataString(q), Ct);
            var text = await response.Content.ReadAsStringAsync(Ct);
            response.StatusCode.Should().BeOneOf([HttpStatusCode.OK, HttpStatusCode.BadRequest], text);
            text.Should().NotContain("fizjo");
            if (response.StatusCode == HttpStatusCode.BadRequest)
                (await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_query")).ValueKind.Should().Be(JsonValueKind.Object);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("de")]
    [InlineData("pl, en")]
    public async Task Language_must_be_one_dictionary_code(string? language)
    {
        using var client = fixture.CreateClient(TestIdentity.ReaderWith("mental", language, "u"));

        var response = await client.GetAsync($"{Routes.Catalog.Search}?q=sen", Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");
    }

    [Fact]
    public async Task Panel_token_without_experience_is_403_and_anonymous_is_401()
    {
        using var panel = fixture.CreateClient(TestIdentity.Admin("operator") with { Language = "pl" });
        (await panel.GetAsync($"{Routes.Catalog.Search}?q=sen", Ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await panel.GetAsync($"{Routes.Catalog.Suggest}?q=sen", Ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var anonymous = fixture.CreateAnonymousClient();
        (await anonymous.GetAsync($"{Routes.Catalog.Search}?q=sen", Ct)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refreshing_a_document_with_the_engine_down_throws_so_the_consumer_retries_and_a_later_refresh_indexes()
    {
        var down = Host(fixture.WithSetting("Meilisearch:Url", "http://127.0.0.1:9"));
        var (contentId, _) = await PublishAsync(_operator, "sen", Body("Melatonina", "Treść."));

        var refresh = () => fixture.SendAsSystemAsync(new RefreshSearchDocumentCommand(contentId, Lang("pl")), down);

        await refresh.Should().ThrowAsync<SearchUnavailableException>();
        (await fixture.EngineDocumentAsync("pl", contentId)).Should().BeNull();
        (await IndexPendingAsync()).Should().Be(1);
        (await _reader.SearchSlugsAsync("melatonina")).Should().Equal("sen");
    }

    [Fact]
    public async Task Search_with_the_engine_unreachable_is_503()
    {
        var down = Host(fixture.WithSetting("Meilisearch:Url", "http://127.0.0.1:9"));
        using var reader = fixture.CreateClient(TestIdentity.Reader("czytelnik-1", "mental", "pl"), down);

        foreach (var url in new[] { $"{Routes.Catalog.Search}?q=sen", $"{Routes.Catalog.Suggest}?q=sen" })
        {
            var response = await reader.GetAsync(url, Ct);
            await response.ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "search_unavailable");
            response.Headers.RetryAfter!.Delta.Should().Be(TimeSpan.FromSeconds(5));
        }
    }

    [Fact]
    public async Task Search_when_the_engine_answers_5xx_is_503()
    {
        await PublishIndexedAsync("sen", Body("Melatonina", "Treść."));
        var failing = Host(fixture.WithServices(services => services.AddHttpClient(MeilisearchIndex.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway)
            {
                Content = new StringContent("<html>bad gateway</html>"),
            })))));
        using var reader = fixture.CreateClient(TestIdentity.Reader("czytelnik-1", "mental", "pl"), failing);

        var response = await reader.GetAsync($"{Routes.Catalog.Search}?q=melatonina", Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "search_unavailable");
    }

    [Fact]
    public async Task Search_when_the_engine_times_out_is_503()
    {
        await PublishIndexedAsync("sen", Body("Melatonina", "Treść."));
        var slow = Host(fixture.WithServices(services => services.AddHttpClient(MeilisearchIndex.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => new StubHandler(async (_, ct) =>
            {
                await Task.Delay(TimeSpan.FromSeconds(30), ct);
                return new HttpResponseMessage(HttpStatusCode.OK);
            }))).WithWebHostBuilder(b => b.UseSetting("Meilisearch:RequestTimeout", "00:00:01")));
        using var reader = fixture.CreateClient(TestIdentity.Reader("czytelnik-1", "mental", "pl"), slow);

        var started = DateTime.UtcNow;
        var response = await reader.GetAsync($"{Routes.Catalog.Search}?q=melatonina", Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "search_unavailable");
        (DateTime.UtcNow - started).Should().BeLessThan(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task A_failing_engine_opens_the_circuit_and_searches_stay_503_without_reaching_it()
    {
        var calls = 0;
        var failing = Host(fixture.WithServices(services => services.AddHttpClient(MeilisearchIndex.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => new StubHandler((_, _) =>
            {
                Interlocked.Increment(ref calls);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway));
            }))));
        using var reader = fixture.CreateClient(TestIdentity.Reader("czytelnik-1", "mental", "pl"), failing);

        for (var i = 0; i < 5; i++)
            await (await reader.GetAsync($"{Routes.Catalog.Search}?q=sen", Ct)).ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "search_unavailable");
        var callsWhenOpen = Volatile.Read(ref calls);

        foreach (var url in new[] { $"{Routes.Catalog.Search}?q=sen", $"{Routes.Catalog.Suggest}?q=sen" })
            await (await reader.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "search_unavailable");

        Volatile.Read(ref calls).Should().Be(callsWhenOpen, "otwarty wyłącznik nie przepuszcza żądań do silnika");
    }

    [Fact]
    public async Task A_repeated_suggest_text_binds_its_first_value()
    {
        var sent = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var capturing = Host(fixture.WithServices(services => services.AddHttpClient(MeilisearchIndex.HttpClientName)
            .AddHttpMessageHandler(() => new CapturingHandler(sent))));
        using var reader = fixture.CreateClient(TestIdentity.Reader("czytelnik-1", "mental", "pl"), capturing);

        (await reader.GetAsync($"{Routes.Catalog.Suggest}?q=melatonina&q=kofeina", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);

        sent.Should().ContainSingle(r => r.Contains("/multi-search"), string.Join(" | ", sent)).Which.Should().Contain("\"q\":\"melatonina\"");
    }

    private sealed class CapturingHandler(System.Collections.Concurrent.ConcurrentQueue<string> sent) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            sent.Enqueue($"{request.Method} {request.RequestUri} " + (request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken)));
            return await base.SendAsync(request, cancellationToken);
        }
    }
    private Task<Guid> IdOfAsync(string slug)
        => fixture.WithTestDbAsync(async db => (await db.Contents.Where(c => c.Slug == Slug.Create(slug).Ok()).Select(c => c.Id).SingleAsync(Ct)).Value);

    [Fact]
    public async Task Reindex_restores_a_wiped_index()
    {
        await PublishIndexedAsync("a", Body("Melatonina A", "Treść."));
        await PublishIndexedAsync("b", Body("Melatonina B", "Treść."));
        var (_, withdrawn) = await PublishIndexedAsync("c", Body("Melatonina C", "Treść."));
        await WithdrawAsync(_operator, withdrawn);
        await PublishIndexedAsync("en", Body("Melatonin", "Text."), "en");
        await fixture.ClearSearchAsync();
        (await _reader.SearchSlugsAsync("melatonina")).Should().BeEmpty();

        var response = await _operator.PostAsync($"{Routes.Editorial.Reindex}?language=pl", null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("indexed").GetInt32().Should().Be(2);
        (await _reader.SearchSlugsAsync("melatonina")).Should().BeEquivalentTo(["a", "b"]);
        using var english = fixture.Reader(language: "en");
        (await english.SearchSlugsAsync("melatonin")).Should().BeEmpty("przebudowano tylko indeks polski");
    }

    [Fact]
    public async Task Reindex_removes_stale_documents_and_picks_up_renamed_tags()
    {
        await PutTagAsync(_operator, "sen", "pl", "Sen");
        await PublishIndexedAsync("sen", Body("Melatonina", "Treść.", tags: ["sen"]));
        var (_, withdrawn) = await PublishIndexedAsync("stary", Body("Melatonina", "Treść."));
        await WithdrawAsync(_operator, withdrawn); // bez dostarczenia: dokument w indeksie jest nieaktualny
        await PutTagAsync(_operator, "sen", "pl", "Wypoczynek nocny");
        (await _reader.SearchSlugsAsync("wypoczynek")).Should().BeEmpty();

        var response = await _operator.PostAsync($"{Routes.Editorial.Reindex}?language=pl", null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await _reader.SearchSlugsAsync("wypoczynek")).Should().Equal("sen");
        (await fixture.EngineDocumentAsync("pl", await IdOfAsync("stary"))).Should().BeNull();
    }

    [Fact]
    public async Task Reindex_works_in_batches()
    {
        await InsertManyPublishedAsync(fixture, "masowy", 230);

        var response = await _operator.PostAsync($"{Routes.Editorial.Reindex}?language=pl", null, Ct);

        (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("indexed").GetInt32().Should().Be(230);
        (await _reader.SearchOkAsync("masowy", "limit=50")).Items().Should().HaveCount(50);
    }

    [Theory]
    [InlineData("editor")]
    [InlineData("author")]
    [InlineData("reviewer")]
    public async Task Reindex_is_for_operators_only(string role)
    {
        using var client = fixture.CreateClient(TestIdentity.Admin(role));
        (await client.PostAsync($"{Routes.Editorial.Reindex}?language=pl", null, Ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _reader.PostAsync($"{Routes.Editorial.Reindex}?language=pl", null, Ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?language=")]
    [InlineData("?language=de")]
    [InlineData("?language=..%2Fx")]
    [InlineData("?language=PL")]
    public async Task Reindex_rejects_an_unknown_language(string query)
    {
        var response = await _operator.PostAsync($"{Routes.Editorial.Root}/search/reindex{query}", null, Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");
    }

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => respond(request, cancellationToken);
    }
}
