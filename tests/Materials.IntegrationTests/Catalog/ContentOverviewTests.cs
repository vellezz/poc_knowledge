using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Materials.Domain.Common;
using Materials.IntegrationTests.Infrastructure;
using static Materials.IntegrationTests.Catalog.AdminApi;
using static Materials.IntegrationTests.Catalog.CourseApi;

namespace Materials.IntegrationTests.Catalog;

[Collection("app")]
public class ContentOverviewTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private const string Photo = "3id2LcOoG1ViorLJ4Yiby0";
    private const string Unused = "0000000000000000000001";

    private readonly HttpClient _author = fixture.CreateClient(TestIdentity.Admin("author", "autor-7"));

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _author.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Mine_are_the_materials_and_the_courses_whose_versions_I_started_or_moved()
    {
        using var other = fixture.CreateClient(TestIdentity.Admin("author", "autor-9"));
        var (started, _, _) = await CreateDraftAsync(_author, "moje");
        var (reviewed, theirVersion, _) = await CreateDraftAsync(other, "sprawdzone");
        await CreateDraftAsync(other, "cudze");
        (await VersionWorkflow.PostAsync(other, theirVersion, Routes.Editorial.VersionActions.Submit)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await VersionWorkflow.PostAsync(_author, theirVersion, Routes.Editorial.VersionActions.Recall)).StatusCode.Should().Be(HttpStatusCode.OK);
        var (myCourse, _, _) = await CreateCourseDraftAsync(_author);
        await CreateCourseDraftAsync(other);

        (await IdsAsync($"{Routes.Editorial.Contents}?mine=true")).Should().BeEquivalentTo([started, reviewed]);
        (await IdsAsync(Routes.Editorial.Contents)).Should().HaveCount(3);
        (await GetJsonAsync(_author, $"{Routes.Editorial.Contents}/counts?mine=true")).GetProperty("all").GetInt32().Should().Be(2);
        (await IdsAsync($"{Routes.Editorial.Courses}?mine=true")).Should().Equal(myCourse);
        (await GetJsonAsync(_author, $"{Routes.Editorial.Courses}/counts?mine=true")).GetProperty("all").GetInt32().Should().Be(1);
        (await GetJsonAsync(_author, $"{Routes.Editorial.Courses}/counts")).GetProperty("all").GetInt32().Should().Be(2);
    }

    [Fact]
    public async Task The_list_filters_and_counts_what_waits_for_someone()
    {
        var (stale, pl, _) = await CreateDraftAsync(_author, "nieaktualne");
        var (en, _) = await CreateVersionAsync(_author, stale, "en", pl);
        await SetStateAsync(fixture, en, VersionState.Published);
        await SetStateAsync(fixture, pl, VersionState.Published);
        var (newer, _) = await CreateVersionAsync(_author, stale, "pl", pl);
        await SetStateAsync(fixture, pl, VersionState.Withdrawn);

        var (overdue, due, row) = await CreateDraftAsync(_author, "po terminie");
        await SaveOkAsync(_author, due, row, Command("Akapit.") with { ReviewDueAt = new DateOnly(2020, 1, 1) });

        var (waiting, inReview, _) = await CreateDraftAsync(_author, "w recenzji");
        await SetStateAsync(fixture, inReview, VersionState.InReview);

        (await ListAsync("stale=true")).Should().BeEmpty("nowa wersja polska nie jest jeszcze opublikowana");
        (await ListAsync("reviewOverdue=true")).Should().BeEmpty("termin liczy się dla opublikowanych");

        await SetStateAsync(fixture, newer, VersionState.Published);
        await SetStateAsync(fixture, due, VersionState.Published);

        (await ListAsync("stale=true")).Should().Equal(stale);
        (await ListAsync("stale=true&language=pl")).Should().BeEmpty();
        (await ListAsync("reviewOverdue=true")).Should().Equal(overdue);
        (await ListAsync("state=in_review")).Should().Equal(waiting);
        var counts = await GetJsonAsync(_author, $"{Routes.Editorial.Contents}/counts");
        counts.GetProperty("inReview").GetInt32().Should().Be(1);
        counts.GetProperty("staleTranslations").GetInt32().Should().Be(1);
        counts.GetProperty("reviewOverdue").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task The_search_reads_titles_topics_summaries_and_texts_without_polish_letters()
    {
        using var editor = fixture.CreateClient(TestIdentity.Admin("editor"));
        (await editor.PutAsJsonAsync($"{Routes.Editorial.Tags}/nawyki/pl", new { name = "Nałogi i nawyki" }, Ct)).EnsureSuccessStatusCode();
        var (byTitle, titled, titleRow) = await CreateDraftAsync(_author);
        await SaveOkAsync(_author, titled, titleRow, Command("Akapit.", "Żółta kartka"));
        var (byTopic, tagged, tagRow) = await CreateDraftAsync(_author, "Kawa");
        await SaveOkAsync(_author, tagged, tagRow, Command("Akapit.", "Kawa") with { Tags = ["nawyki"], Summary = "Krótko o kofeinie" });
        var (byText, written, textRow) = await CreateDraftAsync(_author, "Wieczór");
        await SaveOkAsync(_author, written, textRow, Command("Gaś światło godzinę przed snem.", "Wieczór"));

        (await ListAsync("q=zolta")).Should().Equal(byTitle);
        (await ListAsync("q=nalogi")).Should().Equal(byTopic);
        (await ListAsync("q=kofeinie")).Should().Equal(byTopic);
        (await ListAsync("q=swiatlo")).Should().Equal(byText);
        (await ListAsync("tag=nawyki")).Should().Equal(byTopic);
        var version = (await GetJsonAsync(_author, $"{Routes.Editorial.Contents}?tag=nawyki")).GetProperty("items")[0].GetProperty("versions")[0];
        version.GetProperty("summary").GetString().Should().Be("Krótko o kofeinie");
        version.GetProperty("tags").EnumerateArray().Select(t => t.GetString()).Should().Equal("nawyki");
    }

    [Fact]
    public async Task The_lists_divide_what_waits_for_someone_from_what_is_done()
    {
        var (draft, _, _) = await CreateDraftAsync(_author, "szkic");
        var (done, pl, _) = await CreateDraftAsync(_author, "gotowe");
        await SetStateAsync(fixture, pl, VersionState.Published);
        var (overdue, due, row) = await CreateDraftAsync(_author, "po terminie");
        await SaveOkAsync(_author, due, row, Command("Akapit.") with { ReviewDueAt = new DateOnly(2020, 1, 1) });
        await SetStateAsync(fixture, due, VersionState.Published);
        var (stale, source, _) = await CreateDraftAsync(_author, "nieaktualne");
        var (en, _) = await CreateVersionAsync(_author, stale, "en", source);
        await SetStateAsync(fixture, source, VersionState.Published);
        var (newer, _) = await CreateVersionAsync(_author, stale, "pl", source);
        await SetStateAsync(fixture, source, VersionState.Withdrawn);
        await SetStateAsync(fixture, newer, VersionState.Published);
        await SetStateAsync(fixture, en, VersionState.Published);

        (await ListAsync("todo=true")).Should().BeEquivalentTo([draft, overdue, stale]);
        (await ListAsync("todo=false")).Should().Equal(done);

        var (course, version, courseRow) = await CreateCourseDraftAsync(_author);
        await SaveCourseOkAsync(_author, version, courseRow, CourseCommand("Żółty kurs") with { Experiences = ["mental"] });
        (await ListCoursesAsync("todo=true&q=zolty&experience=mental")).Should().Equal(course);
        (await ListCoursesAsync("experience=fizjo")).Should().BeEmpty();
        await SetCourseStateAsync(fixture, version, VersionState.Published);
        (await ListCoursesAsync("todo=true")).Should().BeEmpty();
        (await ListCoursesAsync("todo=false")).Should().Equal(course);
    }

    [Fact]
    public async Task The_lists_name_who_took_the_last_step()
    {
        using var other = fixture.CreateClient(TestIdentity.Admin("author", "autor-9"));
        var (mine, _, _) = await CreateDraftAsync(_author, "moje");
        var (theirs, _, _) = await CreateDraftAsync(other, "cudze");
        var (course, _, _) = await CreateCourseDraftAsync(other);

        var contents = (await GetJsonAsync(_author, Routes.Editorial.Contents)).GetProperty("items").EnumerateArray()
            .ToDictionary(item => item.GetProperty("id").GetGuid(), item => item.GetProperty("lastActor").GetString());
        var courses = (await GetJsonAsync(_author, Routes.Editorial.Courses)).GetProperty("items").EnumerateArray().Single();

        contents.Should().BeEquivalentTo(new Dictionary<Guid, string?> { [mine] = "autor-7", [theirs] = "autor-9" });
        courses.GetProperty("id").GetGuid().Should().Be(course);
        courses.GetProperty("lastActor").GetString().Should().Be("autor-9");
    }

    [Fact]
    public async Task A_translation_confirmed_by_the_editor_is_no_longer_stale()
    {
        var (contentId, pl, _) = await CreateDraftAsync(_author);
        await SetStateAsync(fixture, pl, VersionState.Published);
        var (en, _) = await CreateVersionAsync(_author, contentId, "en", pl);
        await (await ConfirmAsync(pl)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "version_not_editable");
        var (newer, _) = await CreateVersionAsync(_author, contentId, "pl", pl);
        await (await ConfirmAsync(newer)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "not_translation");
        await SetStateAsync(fixture, pl, VersionState.Withdrawn);
        await SetStateAsync(fixture, newer, VersionState.Published);
        (await GetJsonAsync(_author, $"{Routes.Editorial.Versions}/{en}")).GetProperty("isStale").GetBoolean().Should().BeTrue();

        (await ConfirmAsync(en)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var version = await GetJsonAsync(_author, $"{Routes.Editorial.Versions}/{en}");
        version.GetProperty("isStale").GetBoolean().Should().BeFalse();
        version.GetProperty("sourceVersionId").GetGuid().Should().Be(newer);
    }

    private Task<HttpResponseMessage> ConfirmAsync(Guid versionId) => _author.PostAsync($"{Routes.Editorial.Versions}/{versionId}/confirm-translation", null, Ct);

    [Fact]
    public async Task Where_used_names_the_courses_a_content_is_a_lesson_of()
    {
        var lesson = await CreateContentAsync(_author, "lekcja");
        var (courseId, versionId, row) = await CreateCourseDraftAsync(_author);
        await SaveCourseOkAsync(_author, versionId, row, CourseCommand("Lepszy sen", Module("Moduł", lesson)));

        var use = (await GetJsonAsync(_author, $"{Routes.Editorial.WhereUsed}?kind=content&code={lesson}")).GetProperty("items").EnumerateArray().Single();

        use.GetProperty("courseId").GetGuid().Should().Be(courseId);
        use.GetProperty("placement").GetString().Should().Be("lesson");
        use.GetProperty("title").GetString().Should().Be("Lepszy sen");
    }

    [Fact]
    public async Task Used_media_gives_back_only_the_files_that_are_used()
    {
        var (contentId, versionId, row) = await CreateDraftAsync(_author);
        await SaveOkAsync(_author, versionId, row, Command($"![Opis](media:{Photo})"));
        var (otherId, _, _) = await CreateDraftAsync(_author);
        var all = $"{Routes.Editorial.WhereUsed}/media";
        var url = $"{all}?codes={Photo}&codes={Unused}";

        Codes(await GetJsonAsync(_author, url)).Should().Equal(Photo);
        Codes(await GetJsonAsync(_author, all)).Should().Equal(Photo);
        Codes(await GetJsonAsync(_author, $"{all}?contentId={contentId}")).Should().Equal(Photo);
        Codes(await GetJsonAsync(_author, $"{all}?contentId={otherId}")).Should().BeEmpty();

        await SetStateAsync(fixture, versionId, VersionState.Withdrawn);
        Codes(await GetJsonAsync(_author, url)).Should().BeEmpty();
    }

    [Fact]
    public async Task The_course_list_shows_the_experiences_the_review_date_and_stale_translations()
    {
        var (courseId, pl, row) = await CreateCourseDraftAsync(_author);
        await SaveCourseOkAsync(_author, pl, row, CourseCommand() with { Experiences = ["mental"], ReviewDueAt = new DateOnly(2027, 5, 1) });
        await CreateCourseVersionAsync(_author, courseId, "en", pl);
        await InsertCourseVersionAsync(fixture, courseId, "pl", 2, VersionState.Withdrawn);
        var versions = (await GetJsonAsync(_author, Routes.Editorial.Courses)).GetProperty("items")[0].GetProperty("versions").EnumerateArray().ToList();
        await SetCourseStateAsync(fixture, versions.Single(v => v.GetProperty("versionNo").GetInt32() == 2).GetProperty("id").GetGuid(), VersionState.Withdrawn);

        versions = (await GetJsonAsync(_author, Routes.Editorial.Courses)).GetProperty("items")[0].GetProperty("versions").EnumerateArray().ToList();

        versions.Single(v => v.GetProperty("id").GetGuid() == pl).GetProperty("experiences").EnumerateArray().Select(e => e.GetString()).Should().Equal("mental");
        versions.Single(v => v.GetProperty("id").GetGuid() == pl).GetProperty("reviewDueAt").GetString().Should().Be("2027-05-01");
        versions.Single(v => v.GetProperty("language").GetString() == "en").GetProperty("isStale").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task The_list_goes_through_its_pages_in_every_order_and_counts_every_view()
    {
        var (zebra, zebraVersion, zebraRow) = await CreateDraftAsync(_author, "zebra");
        await SaveOkAsync(_author, zebraVersion, zebraRow, Command("Akapit.", "Żebra") with { ReviewDueAt = new DateOnly(2031, 5, 1) });
        await SetStateAsync(fixture, zebraVersion, VersionState.Published);
        var (lamp, lampVersion, lampRow) = await CreateDraftAsync(_author, "lampa");
        await SaveOkAsync(_author, lampVersion, lampRow, Command("Akapit.", "lampa") with { ReviewDueAt = new DateOnly(2030, 1, 1) });
        await SetStateAsync(fixture, lampVersion, VersionState.Published);
        var (apple, appleVersion, appleRow) = await CreateDraftAsync(_author, "jablko");
        await SaveOkAsync(_author, appleVersion, appleRow, Command("Akapit.", "Ćma"));
        var empty = await CreateContentAsync(_author, "pusty");

        (await PagedAsync("sort=title")).Should().Equal(empty, apple, lamp, zebra);
        (await PagedAsync("sort=title_desc")).Should().Equal(zebra, lamp, apple, empty);
        (await PagedAsync("sort=review")).Should().StartWith([lamp, zebra]).And.HaveCount(4);
        (await PagedAsync("sort=updated_asc")).Should().Equal(zebra, lamp, apple, empty);
        (await PagedAsync("sort=updated")).Should().Equal(empty, apple, lamp, zebra);
        (await PagedAsync("sort=title&state=published")).Should().Equal(lamp, zebra);

        var first = await GetJsonAsync(_author, $"{Routes.Editorial.Contents}?limit=1&sort=title");
        var cursor = Uri.EscapeDataString(first.GetProperty("nextCursor").GetString()!);
        await (await _author.GetAsync($"{Routes.Editorial.Contents}?limit=1&sort=updated&cursor={cursor}", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_cursor");
        await (await _author.GetAsync($"{Routes.Editorial.Contents}?sort=nope", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_parameter");

        var counts = await GetJsonAsync(_author, $"{Routes.Editorial.Contents}/counts");
        counts.GetProperty("all").GetInt32().Should().Be(4);
        counts.GetProperty("todo").GetInt32().Should().Be(2);
        counts.GetProperty("draft").GetInt32().Should().Be(1);
        counts.GetProperty("published").GetInt32().Should().Be(2);
        counts.GetProperty("withdrawn").GetInt32().Should().Be(0);
        var narrowed = await GetJsonAsync(_author, $"{Routes.Editorial.Contents}/counts?q=lampa");
        narrowed.GetProperty("all").GetInt32().Should().Be(1);
        narrowed.GetProperty("published").GetInt32().Should().Be(1);
        narrowed.GetProperty("draft").GetInt32().Should().Be(0);
    }

    [Fact]
    public async Task The_courses_go_through_their_pages_in_every_order_and_count_every_view()
    {
        async Task<Guid> CourseAsync(string title, VersionState state)
        {
            var (course, version, row) = await CreateCourseDraftAsync(_author, title);
            await SaveCourseOkAsync(_author, version, row, CourseCommand(title));
            await SetCourseStateAsync(fixture, version, state);
            return course;
        }

        var sleep = await CourseAsync("Sen", VersionState.Published);
        var breath = await CourseAsync("oddech", VersionState.Draft);
        var back = await CourseAsync("Łopatki", VersionState.InReview);

        (await PagedAsync("sort=title", Routes.Editorial.Courses)).Should().Equal(back, breath, sleep);
        (await PagedAsync("sort=title_desc", Routes.Editorial.Courses)).Should().Equal(sleep, breath, back);
        (await PagedAsync("sort=updated_asc", Routes.Editorial.Courses)).Should().Equal(sleep, breath, back);
        (await PagedAsync("sort=review", Routes.Editorial.Courses)).Should().HaveCount(3);

        var counts = await GetJsonAsync(_author, $"{Routes.Editorial.Courses}/counts");
        counts.GetProperty("all").GetInt32().Should().Be(3);
        counts.GetProperty("todo").GetInt32().Should().Be(2);
        counts.GetProperty("draft").GetInt32().Should().Be(1);
        counts.GetProperty("inReview").GetInt32().Should().Be(1);
        counts.GetProperty("published").GetInt32().Should().Be(1);
        (await GetJsonAsync(_author, $"{Routes.Editorial.Courses}/counts?q=oddech")).GetProperty("all").GetInt32().Should().Be(1);
    }

    /// <summary>Everything the list gives, read one row at a time.</summary>
    private async Task<List<Guid>> PagedAsync(string filter, string list = Routes.Editorial.Contents)
    {
        var ids = new List<Guid>();
        string? cursor = null;
        do
        {
            var page = await GetJsonAsync(_author, $"{list}?limit=1&{filter}{(cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}")}");
            ids.AddRange(page.GetProperty("items").EnumerateArray().Select(c => c.GetProperty("id").GetGuid()));
            cursor = page.GetProperty("nextCursor").GetString();
        }
        while (cursor is not null);
        return ids;
    }

    private Task<List<Guid>> ListAsync(string filter) => IdsAsync($"{Routes.Editorial.Contents}?{filter}");

    private Task<List<Guid>> ListCoursesAsync(string filter) => IdsAsync($"{Routes.Editorial.Courses}?{filter}");

    private async Task<List<Guid>> IdsAsync(string url)
        => [.. (await GetJsonAsync(_author, url)).GetProperty("items").EnumerateArray().Select(c => c.GetProperty("id").GetGuid())];

    private static IEnumerable<string?> Codes(JsonElement list) => list.GetProperty("items").EnumerateArray().Select(c => c.GetString());
}
