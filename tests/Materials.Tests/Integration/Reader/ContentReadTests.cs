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
using static Materials.Tests.Integration.Reader.ReaderApi;

namespace Materials.Tests.Integration.Reader;

/// <summary>Materiały dla czytelnika: lista z filtrami i kursorem, sortowanie po tytule, szczegóły, ETag, batch, offline.</summary>
[Collection("app")]
public class ContentReadTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));
    private readonly HttpClient _reader = fixture.Reader();

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _operator.Dispose();
        _reader.Dispose();
        return ValueTask.CompletedTask;
    }

    // --- lista ---

    [Fact]
    public async Task The_list_returns_summaries_of_published_versions_without_null_fields()
    {
        await PutTagAsync(_operator, "sen", "pl", "Sen");
        await PutTagAsync(_operator, "sen", "en", "Sleep");
        var command = Publishable("O śnie") with
        {
            Summary = "Krótko", DurationSec = 300, Level = "basic", AgeBand = "adult", Tags = ["sen"],
            MinAppVersion = "2.1.0", AllowOffline = true, OfflineSizeBytes = 1234,
        };
        var (contentId, versionId) = await PublishAsync(_operator, "o-snie", command, type: "audio");
        await PublishAsync(_operator, "bez-pol", Publishable("Bez pól"));

        var response = await _reader.GetAsync(Routes.Catalog.Contents, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, text);
        var items = JsonDocument.Parse(text).RootElement.Items();

        items.Slugs().Should().BeEquivalentTo("o-snie", "bez-pol");
        var summary = items.Single(i => i.GetProperty("slug").GetString() == "o-snie");
        summary.GetProperty("id").GetGuid().Should().Be(contentId);
        summary.GetProperty("type").GetString().Should().Be("audio");
        summary.GetProperty("versionId").GetGuid().Should().Be(versionId);
        summary.GetProperty("language").GetString().Should().Be("pl");
        summary.GetProperty("title").GetString().Should().Be("O śnie");
        summary.GetProperty("summary").GetString().Should().Be("Krótko");
        summary.GetProperty("durationSec").GetInt32().Should().Be(300);
        summary.GetProperty("level").GetString().Should().Be("basic");
        summary.GetProperty("ageBand").GetString().Should().Be("adult");
        summary.GetProperty("minAppVersion").GetString().Should().Be("2.1.0");
        summary.GetProperty("allowOffline").GetBoolean().Should().BeTrue();
        summary.GetProperty("publishedAt").GetDateTimeOffset().Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
        var tag = summary.GetProperty("tags").EnumerateArray().Single();
        tag.GetProperty("code").GetString().Should().Be("sen");
        tag.GetProperty("name").GetString().Should().Be("Sen");

        var bare = items.Single(i => i.GetProperty("slug").GetString() == "bez-pol");
        foreach (var absent in new[] { "summary", "durationSec", "level", "ageBand", "minAppVersion" })
            bare.TryGetProperty(absent, out _).Should().BeFalse($"null {absent} jest pomijane");
        bare.GetProperty("tags").GetArrayLength().Should().Be(0);
        JsonDocument.Parse(text).RootElement.TryGetProperty("nextCursor", out _).Should().BeFalse("ostatnia strona nie ma kursora");
        text.Should().NotContain("null");
    }

    [Fact]
    public async Task Newest_is_the_default_order()
    {
        var now = DateTimeOffset.UtcNow;
        await InsertPublishedAsync(fixture, "stary", "Stary", now.AddDays(-2));
        await InsertPublishedAsync(fixture, "nowy", "Nowy", now.AddDays(-1));
        await InsertPublishedAsync(fixture, "sredni", "Średni", now.AddDays(-1.5));

        (await _reader.ReadOkAsync(Routes.Catalog.Contents)).Items().Slugs().Should().Equal("nowy", "sredni", "stary");
        (await _reader.ReadOkAsync($"{Routes.Catalog.Contents}?sort=newest")).Items().Slugs().Should().Equal("nowy", "sredni", "stary");
    }

    [Fact]
    public async Task Each_filter_works_alone_and_all_filters_combine_with_and()
    {
        await PutTagAsync(_operator, "sen", "pl", "Sen");
        await PutTagAsync(_operator, "stres", "pl", "Stres");
        var at = DateTimeOffset.UtcNow.AddHours(-1);
        await InsertPublishedAsync(fixture, "pasuje", "A", at, type: ContentType.Audio, level: "basic", ageBand: "adult", tags: ["sen", "stres"]);
        await InsertPublishedAsync(fixture, "inny-typ", "B", at.AddMinutes(-1), type: ContentType.Video, level: "basic", ageBand: "adult", tags: ["sen"]);
        await InsertPublishedAsync(fixture, "inny-tag", "C", at.AddMinutes(-2), type: ContentType.Audio, level: "basic", ageBand: "adult", tags: ["stres"]);
        await InsertPublishedAsync(fixture, "inny-poziom", "D", at.AddMinutes(-3), type: ContentType.Audio, level: "advanced", ageBand: "adult", tags: ["sen"]);
        await InsertPublishedAsync(fixture, "inny-wiek", "E", at.AddMinutes(-4), type: ContentType.Audio, level: "basic", ageBand: "teen", tags: ["sen"]);

        (await _reader.ReadOkAsync($"{Routes.Catalog.Contents}?type=audio")).Items().Slugs().Should().BeEquivalentTo("pasuje", "inny-tag", "inny-poziom", "inny-wiek");
        (await _reader.ReadOkAsync($"{Routes.Catalog.Contents}?tag=sen")).Items().Slugs().Should().BeEquivalentTo("pasuje", "inny-typ", "inny-poziom", "inny-wiek");
        (await _reader.ReadOkAsync($"{Routes.Catalog.Contents}?level=basic")).Items().Slugs().Should().BeEquivalentTo("pasuje", "inny-typ", "inny-tag", "inny-wiek");
        (await _reader.ReadOkAsync($"{Routes.Catalog.Contents}?ageBand=adult")).Items().Slugs().Should().BeEquivalentTo("pasuje", "inny-typ", "inny-tag", "inny-poziom");
        (await _reader.ReadOkAsync($"{Routes.Catalog.Contents}?type=audio&tag=sen&level=basic&ageBand=adult")).Items().Slugs().Should().Equal("pasuje");
        (await _reader.ReadOkAsync($"{Routes.Catalog.Contents}?type=article")).Items().Should().BeEmpty();
    }

    [Theory]
    [InlineData($"{Routes.Catalog.Contents}?type=podcast", "invalid_parameter")]
    [InlineData($"{Routes.Catalog.Contents}?sort=popular", "invalid_parameter")]
    [InlineData($"{Routes.Catalog.Contents}?limit=0", "invalid_parameter")]
    [InlineData($"{Routes.Catalog.Contents}?limit=51", "invalid_parameter")]
    [InlineData($"{Routes.Catalog.Contents}?cursor=nie-kursor", "invalid_cursor")]
    [InlineData($"{Routes.Catalog.Contents}?cursor=e30", "invalid_cursor")]
    public async Task Bad_list_parameters_are_400(string url, string code)
        => await (await _reader.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, code);

    [Fact]
    public async Task A_limit_of_50_is_allowed()
        => await _reader.ReadOkAsync($"{Routes.Catalog.Contents}?limit=50");

    [Theory]
    [InlineData("newest", "title")]
    [InlineData("title", "newest")]
    public async Task A_cursor_from_one_sort_is_rejected_by_the_other(string producedBy, string usedWith)
    {
        await InsertManyPublishedAsync(fixture, "m", 3);
        var cursor = (await _reader.ReadOkAsync($"{Routes.Catalog.Contents}?sort={producedBy}&limit=1")).NextCursor();
        cursor.Should().NotBeNull();

        (await _reader.ReadOkAsync($"{Routes.Catalog.Contents}?sort={producedBy}&limit=1&cursor={cursor}")).Items().Should().HaveCount(1);
        await (await _reader.GetAsync($"{Routes.Catalog.Contents}?sort={usedWith}&limit=1&cursor={cursor}", Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_cursor");
    }

    [Theory]
    [InlineData("newest")]
    [InlineData("title")]
    public async Task Walking_45_items_with_limit_20_gives_20_20_5_without_repeats_or_gaps_while_a_new_content_is_published(string sort)
    {
        var ids = await InsertManyPublishedAsync(fixture, "m", 45);

        var pages = await _reader.WalkAsync($"{Routes.Catalog.Contents}?sort={sort}&limit=20", async page =>
        {
            if (page == 1)
            {
                // Nowy materiał w trakcie przeglądania: najnowszy i pierwszy alfabetycznie, więc przed kursorem w obu porządkach.
                var (newId, _) = await PublishAsync(_operator, "nowy", Publishable("Aaa nowy"));
                newId.Should().NotBeEmpty();
            }
        });

        pages.Select(p => p.Count).Should().Equal(20, 20, 5);
        var seen = pages.SelectMany(p => p).Ids();
        seen.Should().OnlyHaveUniqueItems();
        seen.Should().BeEquivalentTo(ids);
    }

    [Fact]
    public async Task Title_keyset_handles_ties_by_id()
    {
        var at = DateTimeOffset.UtcNow.AddHours(-1);
        var ids = new List<Guid>();
        for (var i = 0; i < 15; i++)
        {
            ids.Add(await InsertPublishedAsync(fixture, $"a-{i}", "Sen", at.AddSeconds(-i)));
            ids.Add(await InsertPublishedAsync(fixture, $"b-{i}", "sen", at.AddSeconds(-i))); // ta sama kolacja (CI) — remis
            ids.Add(await InsertPublishedAsync(fixture, $"c-{i}", "Łąka", at));
        }

        var pages = await _reader.WalkAsync($"{Routes.Catalog.Contents}?sort=title&limit=7");
        var seen = pages.SelectMany(p => p).ToList();
        seen.Ids().Should().OnlyHaveUniqueItems().And.BeEquivalentTo(ids);
        // Po polsku Ł jest po L, a przed S.
        seen.Take(15).Select(s => s.GetProperty("title").GetString()).Should().AllBe("Łąka");
        seen.Skip(15).Select(s => s.GetProperty("title").GetString()!.ToLowerInvariant()).Should().AllBe("sen");
    }

    [Fact]
    public async Task Sorting_by_title_in_polish_uses_the_collation_from_the_language_dictionary()
    {
        var at = DateTimeOffset.UtcNow.AddHours(-1);
        string[] titles = ["Tygrys", "Ściana", "Sowa", "Mysz", "Łabędź", "Kot"];
        for (var i = 0; i < titles.Length; i++)
            await InsertPublishedAsync(fixture, $"t-{i}", titles[i], at.AddSeconds(i));

        var expected = new[] { "Kot", "Łabędź", "Mysz", "Sowa", "Ściana", "Tygrys" };
        (await _reader.ReadOkAsync($"{Routes.Catalog.Contents}?sort=title")).Items().Select(i => i.GetProperty("title").GetString())
            .Should().Equal(expected);

        // Keyset na granicach stron z polskimi literami daje ten sam porządek.
        var pages = await _reader.WalkAsync($"{Routes.Catalog.Contents}?sort=title&limit=2");
        pages.SelectMany(p => p).Select(i => i.GetProperty("title").GetString()).Should().Equal(expected);
    }

    // --- szczegóły ---

    private const string DetailBody = """
        ## Sen {#s1}

        Za zasypianie odpowiada [melatonina](term:melatonina), źródło [1](cite:z1).

        ![Fazy snu](media:1vBzKnY4HTEUe0WykeWiuJ)

        :::embed{#e1 kind=quiz code=3id2LcOoG1ViorLJ4Yiby0}
        :::
        """;

    private async Task<(Guid ContentId, Guid VersionId)> PublishDetailedAsync()
    {
        await PutTagAsync(_operator, "sen", "pl", "Sen");
        await PutTagAsync(_operator, "sen", "en", "Sleep");
        await PutTermAsync(_operator, "melatonina", "pl", "Melatonina", "Hormon snu.");
        await PutTermAsync(_operator, "kofeina", "pl", "Kofeina", "Nieużyta w treści.");
        await PutPersonAsync(_operator, "anna", "pl", "Anna Nowak", "dr", "Lekarka snu.", SampleIds.Id2);
        await PutPersonAsync(_operator, "anna", "en", "Anna Nowak (EN)");
        await PutPersonAsync(_operator, "jan", "pl", "Jan Kowalski");
        var command = Publishable("Sen", DetailBody) with
        {
            Tags = ["sen"], CompletionPercent = 80, CompletionMinSec = 60,
            Persons = [new PersonRef("jan", "reviewer"), new PersonRef("anna", "author")],
            Sources = [new SourceItem("z1", "Raport o śnie", "https://example.org/raport", "10.1000/xyz")],
            FollowUps =
            [
                new FollowUpItem("exercise", SampleIds.Id1, "Ćwicz", null, false),
                new FollowUpItem("quiz", SampleIds.Id3, "Sprawdź się", "suggests", false),
            ],
            RequiredQuizCodes = [SampleIds.SenQuiz1],
        };
        return await PublishAsync(_operator, "sen", command);
    }

    [Fact]
    public async Task Details_carry_the_stored_body_json_and_no_markdown()
    {
        var (contentId, versionId) = await PublishDetailedAsync();

        var response = await _reader.GetAsync($"{Routes.Catalog.Contents}/sen", Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, text);
        var detail = JsonDocument.Parse(text).RootElement;

        var stored = await fixture.WithCatalogAsync(db => db.ContentVersions.AsNoTracking().SingleAsync(v => v.Id == versionId, Ct));
        JsonElement.DeepEquals(detail.GetProperty("body"), JsonDocument.Parse(stored.BodyJson).RootElement).Should().BeTrue();
        detail.GetProperty("bodySchemaVersion").GetInt32().Should().Be(stored.BodySchemaVersion);
        detail.GetProperty("summary").GetProperty("id").GetGuid().Should().Be(contentId);
        detail.GetProperty("summary").GetProperty("versionId").GetGuid().Should().Be(versionId);

        text.Should().NotContainEquivalentOf("markdown");
        text.Should().NotContain("](term:").And.NotContain(":::embed").And.NotContain("{#s1}");
    }

    [Fact]
    public async Task Details_resolve_persons_tags_terms_sources_follow_ups_and_completion_in_the_request_language()
    {
        await PublishDetailedAsync();

        var detail = await _reader.ReadOkAsync($"{Routes.Catalog.Contents}/sen");

        var persons = detail.GetProperty("persons").EnumerateArray().ToList();
        persons.Select(p => p.GetProperty("code").GetString()).Should().Equal("jan", "anna");
        var anna = persons[1];
        anna.GetProperty("name").GetString().Should().Be("Anna Nowak");
        anna.GetProperty("title").GetString().Should().Be("dr");
        anna.GetProperty("bio").GetString().Should().Be("Lekarka snu.");
        anna.GetProperty("photoMediaCode").GetString().Should().Be(SampleIds.Id2);
        anna.GetProperty("role").GetString().Should().Be("author");
        persons[0].GetProperty("role").GetString().Should().Be("reviewer");
        persons[0].TryGetProperty("photoMediaCode", out _).Should().BeFalse();

        detail.GetProperty("summary").GetProperty("tags").EnumerateArray().Single().GetProperty("name").GetString().Should().Be("Sen");

        var term = detail.GetProperty("terms").EnumerateArray().Single();
        term.GetProperty("code").GetString().Should().Be("melatonina");
        term.GetProperty("name").GetString().Should().Be("Melatonina");
        term.GetProperty("definition").GetString().Should().Be("Hormon snu.");

        var source = detail.GetProperty("sources").EnumerateArray().Single();
        source.GetProperty("code").GetString().Should().Be("z1");
        source.GetProperty("text").GetString().Should().Be("Raport o śnie");
        source.GetProperty("url").GetString().Should().Be("https://example.org/raport");
        source.GetProperty("doi").GetString().Should().Be("10.1000/xyz");

        var followUps = detail.GetProperty("followUps").EnumerateArray().ToList();
        followUps.Select(f => (f.GetProperty("kind").GetString(), f.GetProperty("code").GetString(), f.GetProperty("label").GetString(), f.GetProperty("role").GetString()))
            .Should().Equal(("exercise", SampleIds.Id1, "Ćwicz", "suggests"), ("quiz", SampleIds.Id3, "Sprawdź się", "suggests"));

        var completion = detail.GetProperty("completion");
        completion.GetProperty("percent").GetInt32().Should().Be(80);
        completion.GetProperty("minSec").GetInt32().Should().Be(60);
        completion.GetProperty("requiredQuizCodes").EnumerateArray().Select(c => c.GetString()).Should().Equal(SampleIds.SenQuiz1);

        detail.GetProperty("mediaCodes").EnumerateArray().Select(c => c.GetString()).Should().Equal(SampleIds.FazySnu);
    }

    [Fact]
    public async Task A_person_without_a_row_in_the_request_language_is_omitted()
    {
        await PublishDetailedAsync();
        await fixture.WithCatalogAsync(db => db.People.Where(p => p.Code == "jan").ExecuteDeleteAsync(Ct));

        var detail = await _reader.ReadOkAsync($"{Routes.Catalog.Contents}/sen");
        detail.GetProperty("persons").EnumerateArray().Select(p => p.GetProperty("code").GetString()).Should().Equal("anna");
    }

    [Fact]
    public async Task Tag_and_person_names_follow_the_language_of_the_request()
    {
        var (contentId, _) = await PublishDetailedAsync();
        await PutTermAsync(_operator, "melatonina", "en", "Melatonin", "Sleep hormone.");
        await PublishVersionAsync(_operator, contentId, Publishable("Sleep", "Melatonin is [melatonin](term:melatonina).") with
        {
            Tags = ["sen"], Persons = [new PersonRef("anna", "author")],
        }, "en");

        using var english = fixture.Reader(language: "en");
        var detail = await english.ReadOkAsync($"{Routes.Catalog.Contents}/sen");
        detail.GetProperty("summary").GetProperty("language").GetString().Should().Be("en");
        detail.GetProperty("summary").GetProperty("tags").EnumerateArray().Single().GetProperty("name").GetString().Should().Be("Sleep");
        detail.GetProperty("persons").EnumerateArray().Single().GetProperty("name").GetString().Should().Be("Anna Nowak (EN)");
        detail.GetProperty("terms").EnumerateArray().Single().GetProperty("definition").GetString().Should().Be("Sleep hormone.");
    }

    [Fact]
    public async Task An_unknown_slug_is_404()
        => await (await _reader.GetAsync($"{Routes.Catalog.Contents}/nie-ma", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");

    // --- ETag ---

    private async Task<HttpResponseMessage> GetWithEtagAsync(string url, string? etag)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (etag is not null)
            request.Headers.TryAddWithoutValidation("If-None-Match", etag);
        return await _reader.SendAsync(request, Ct);
    }

    [Fact]
    public async Task The_detail_has_a_strong_etag_and_cache_headers_and_a_matching_if_none_match_is_304_without_body()
    {
        await PublishDetailedAsync();

        var first = await GetWithEtagAsync($"{Routes.Catalog.Contents}/sen", null);
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        var etag = first.Headers.ETag;
        etag.Should().NotBeNull();
        etag!.IsWeak.Should().BeFalse();
        etag.Tag.Should().MatchRegex("^\"[0-9a-f]{32}\"$");
        first.Headers.CacheControl!.Private.Should().BeTrue();
        first.Headers.CacheControl.NoCache.Should().BeTrue();
        first.Headers.Vary.Should().Contain("Accept-Language").And.Contain("Authorization");

        var again = await GetWithEtagAsync($"{Routes.Catalog.Contents}/sen", null);
        again.Headers.ETag!.Tag.Should().Be(etag.Tag, "ta sama odpowiedź ma ten sam ETag");

        var notModified = await GetWithEtagAsync($"{Routes.Catalog.Contents}/sen", etag.Tag);
        notModified.StatusCode.Should().Be(HttpStatusCode.NotModified);
        (await notModified.Content.ReadAsByteArrayAsync(Ct)).Should().BeEmpty();
        notModified.Headers.ETag!.Tag.Should().Be(etag.Tag);
        notModified.Headers.CacheControl!.NoCache.Should().BeTrue();

        (await GetWithEtagAsync($"{Routes.Catalog.Contents}/sen", "*")).StatusCode.Should().Be(HttpStatusCode.NotModified);
        (await GetWithEtagAsync($"{Routes.Catalog.Contents}/sen", $"\"inny\", {etag.Tag}")).StatusCode.Should().Be(HttpStatusCode.NotModified);
        (await GetWithEtagAsync($"{Routes.Catalog.Contents}/sen", "\"inny\"")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Publishing_a_new_version_changes_the_etag()
    {
        var (contentId, _) = await PublishDetailedAsync();
        var etag = (await GetWithEtagAsync($"{Routes.Catalog.Contents}/sen", null)).Headers.ETag!.Tag;

        await PublishVersionAsync(_operator, contentId, Publishable("Sen, wydanie 2"));

        var response = await GetWithEtagAsync($"{Routes.Catalog.Contents}/sen", etag);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.ETag!.Tag.Should().NotBe(etag);
        (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("summary").GetProperty("title").GetString().Should().Be("Sen, wydanie 2");
    }

    [Fact]
    public async Task Changing_the_definition_of_a_used_term_changes_the_etag()
    {
        await PublishDetailedAsync();
        var etag = (await GetWithEtagAsync($"{Routes.Catalog.Contents}/sen", null)).Headers.ETag!.Tag;

        await PutTermAsync(_operator, "kofeina", "pl", "Kofeina", "Nieużyte pojęcie nie zmienia odpowiedzi.");
        (await GetWithEtagAsync($"{Routes.Catalog.Contents}/sen", etag)).StatusCode.Should().Be(HttpStatusCode.NotModified);

        await PutTermAsync(_operator, "melatonina", "pl", "Melatonina", "Nowa definicja.");
        var response = await GetWithEtagAsync($"{Routes.Catalog.Contents}/sen", etag);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.ETag!.Tag.Should().NotBe(etag);
    }

    // --- batch ---

    [Fact]
    public async Task Batch_returns_visible_summaries_in_request_order_ids_first_then_slugs_without_duplicates()
    {
        var at = DateTimeOffset.UtcNow.AddHours(-1);
        var a = await InsertPublishedAsync(fixture, "a", "A", at);
        var b = await InsertPublishedAsync(fixture, "b", "B", at);
        var c = await InsertPublishedAsync(fixture, "c", "C", at);
        await InsertPublishedAsync(fixture, "d", "D", at);

        var result = await _reader.BatchOkAsync(new
        {
            ids = new[] { c, Guid.NewGuid(), a, c },
            slugs = new[] { "d", "nie-ma", "a", "b" },
        });

        result.ValueKind.Should().Be(JsonValueKind.Array);
        result.EnumerateArray().Slugs().Should().Equal("c", "a", "d", "b");
        result.EnumerateArray().Ids().Should().Contain(b);
    }

    [Fact]
    public async Task Batch_accepts_only_ids_or_only_slugs_and_an_empty_request()
    {
        var a = await InsertPublishedAsync(fixture, "a", "A", DateTimeOffset.UtcNow.AddHours(-1));

        (await _reader.BatchOkAsync(new { ids = new[] { a } })).EnumerateArray().Slugs().Should().Equal("a");
        (await _reader.BatchOkAsync(new { slugs = new[] { "a" } })).EnumerateArray().Slugs().Should().Equal("a");
        (await _reader.BatchOkAsync(new { })).GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Batch_of_more_than_100_entries_is_400()
    {
        var ids = Enumerable.Range(0, 60).Select(_ => Guid.NewGuid()).ToArray();
        var slugs = Enumerable.Range(0, 41).Select(i => $"s-{i}").ToArray();

        await (await _reader.PostAsJsonAsync(Routes.Catalog.ContentsBatch, new { ids, slugs }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_parameter");
        (await _reader.BatchOkAsync(new { ids, slugs = slugs.Take(40) })).GetArrayLength().Should().Be(0);
    }

    // --- offline ---

    [Fact]
    public async Task The_offline_package_has_the_detail_media_codes_and_size()
    {
        await PutPersonAsync(_operator, "anna", "pl", "Anna", photoMediaCode: SampleIds.Id2);
        await PublishAsync(_operator, "na-droge", Publishable("Offline", DetailBodyWithoutReferences) with
        {
            AllowOffline = true, OfflineSizeBytes = 4096, Persons = [new PersonRef("anna", "author")],
        });

        var package = await _reader.ReadOkAsync($"{Routes.Catalog.Contents}/na-droge/offline");

        package.GetProperty("content").GetProperty("summary").GetProperty("slug").GetString().Should().Be("na-droge");
        package.GetProperty("content").GetProperty("body").GetProperty("blocks").GetArrayLength().Should().BeGreaterThan(0);
        package.GetProperty("sizeBytes").GetInt64().Should().Be(4096);
        package.GetProperty("mediaCodes").EnumerateArray().Select(c => c.GetString())
            .Should().BeEquivalentTo(SampleIds.FazySnu, SampleIds.Id2);
    }

    private const string DetailBodyWithoutReferences = """
        ## Sen {#s1}

        ![Fazy snu](media:1vBzKnY4HTEUe0WykeWiuJ)
        """;

    [Fact]
    public async Task The_offline_package_size_is_0_when_not_given()
    {
        await PublishAsync(_operator, "na-droge", Publishable("Offline") with { AllowOffline = true });

        (await _reader.ReadOkAsync($"{Routes.Catalog.Contents}/na-droge/offline")).GetProperty("sizeBytes").GetInt64().Should().Be(0);
    }

    [Fact]
    public async Task A_content_that_does_not_allow_offline_is_409_and_an_invisible_one_is_404()
    {
        await PublishAsync(_operator, "online", Publishable("Online"));
        await PublishAsync(_operator, "fizjo", Publishable("Fizjo", "Treść.", "fizjo") with { AllowOffline = true });

        await (await _reader.GetAsync($"{Routes.Catalog.Contents}/online/offline", Ct)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "offline_not_allowed");
        await (await _reader.GetAsync($"{Routes.Catalog.Contents}/fizjo/offline", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await _reader.GetAsync($"{Routes.Catalog.Contents}/nie-ma/offline", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
    }
}
