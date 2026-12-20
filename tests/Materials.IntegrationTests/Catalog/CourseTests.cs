using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Courses;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.IntegrationTests.Catalog.AdminApi;
using static Materials.IntegrationTests.Catalog.CourseApi;

namespace Materials.IntegrationTests.Catalog;

[Collection("app")]
public class CourseTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _author = fixture.CreateClient(TestIdentity.Admin("author", "autor-1"));
    private readonly HttpClient _reviewer = fixture.CreateClient(TestIdentity.Admin("reviewer", "recenzent-1"));
    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _author.Dispose();
        _reviewer.Dispose();
        _operator.Dispose();
        return ValueTask.CompletedTask;
    }

    private Task<Guid> ContentAsync(string name) => CreateContentAsync(_author, name);

    [Fact]
    public async Task Creating_a_course_stores_it()
    {
        var id = await CreateCourseAsync(_author);

        var course = await fixture.WithTestDbAsync(db => db.Courses.AsNoTracking().SingleAsync(c => c.Id == CourseId.From(id), Ct));
        course.IsDeleted.Should().BeFalse();
        course.CreatedAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task The_editorial_detail_of_a_course_version_lists_the_media_codes_of_its_body()
    {
        var (_, version, rowVersion) = await CourseApi.CreateCourseDraftAsync(_author, "kurs-z-obrazem");
        await CourseApi.SaveCourseOkAsync(_author, version, rowVersion,
            CourseApi.CourseCommand("Kurs") with { BodyMarkdown = "![Fazy snu](media:1vBzKnY4HTEUe0WykeWiuJ)" });

        var detail = await GetJsonAsync(_author, $"{Routes.Editorial.CourseVersions}/{version}");

        detail.GetProperty("mediaCodes").EnumerateArray().Select(c => c.GetString()).Should().Equal("1vBzKnY4HTEUe0WykeWiuJ");
    }

    [Fact]
    public async Task A_lesson_of_the_editorial_detail_tells_the_type_the_titles_and_the_states_of_its_content()
    {
        var content = await CreateContentAsync(_author, "oddech", "audio");
        var (pl, plRow) = await CreateVersionAsync(_author, content);
        await SaveOkAsync(_author, pl, plRow, Command("Akapit.", "Oddech 4-7-8"));
        await CreateVersionAsync(_author, content, "en", pl);
        await SetStateAsync(fixture, pl, VersionState.Published);
        var (_, version, rowVersion) = await CreateCourseDraftAsync(_author);
        await SaveCourseOkAsync(_author, version, rowVersion, CourseCommand("Kurs", Module("Tydzień 1", content)));

        var lesson = (await GetJsonAsync(_author, $"{Routes.Editorial.CourseVersions}/{version}")).GetProperty("modules")[0].GetProperty("lessons")[0];

        lesson.GetProperty("contentId").GetGuid().Should().Be(content);
        lesson.GetProperty("type").GetString().Should().Be("audio");
        lesson.GetProperty("versions").EnumerateArray()
            .Select(v => (v.GetProperty("language").GetString(), v.GetProperty("versionNo").GetInt32(), v.GetProperty("state").GetString(), v.GetProperty("title").GetString()))
            .Should().Equal(("en", 1, "draft", "Oddech 4-7-8"), ("pl", 1, "published", "Oddech 4-7-8"));
    }

    [Fact]
    public async Task A_reviewer_cannot_create_a_course_or_a_version()
    {
        (await _reviewer.PostAsync(Routes.Editorial.Courses, null, Ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var courseId = await CreateCourseAsync(_author);
        (await _reviewer.PostAsJsonAsync($"{Routes.Editorial.Courses}/{courseId}/versions", new { language = "pl" }, Ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_new_course_version_is_an_empty_draft_with_a_log_row()
    {
        var (courseId, versionId, rowVersion) = await CreateCourseDraftAsync(_author);

        rowVersion.Should().NotBeNullOrEmpty();
        var version = await LoadCourseVersionAsync(fixture, versionId);
        version.CourseId.Should().Be(courseId);
        (version.Language, version.VersionNo, version.State, version.Title).Should().Be(("pl", 1, VersionState.Draft, string.Empty));
        version.Modules.Should().BeEmpty();
        var log = (await fixture.OfCourseVersionAsync(versionId)).Single();
        (log.FromState, log.ToState, log.UserId).Should().Be((null, VersionState.Draft, "autor-1"));
    }

    [Fact]
    public async Task Creating_a_version_in_an_unknown_language_is_422_and_for_an_unknown_course_404()
    {
        var courseId = await CreateCourseAsync(_author);

        await (await _author.PostAsJsonAsync($"{Routes.Editorial.Courses}/{courseId}/versions", new { language = "xx" }, Ct))
            .ShouldBeValidationErrorAsync("unknown_language", field: "language");
        await (await _author.PostAsJsonAsync($"{Routes.Editorial.Courses}/{Guid.NewGuid()}/versions", new { language = "pl" }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task Only_one_open_version_per_course_and_language_and_the_version_number_is_max_plus_one()
    {
        var (courseId, first, _) = await CreateCourseDraftAsync(_author);

        await (await _author.PostAsJsonAsync($"{Routes.Editorial.Courses}/{courseId}/versions", new { language = "pl" }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "open_version_exists");
        var (english, _) = await CreateCourseVersionAsync(_author, courseId, "en");
        (await LoadCourseVersionAsync(fixture, english)).VersionNo.Should().Be(1, "numeracja jest osobna dla każdego języka");

        await SetCourseStateAsync(fixture, first, VersionState.Published);
        var (second, _) = await CreateCourseVersionAsync(_author, courseId, "pl");
        (await LoadCourseVersionAsync(fixture, second)).VersionNo.Should().Be(2);

        await SetCourseStateAsync(fixture, second, VersionState.Withdrawn);
        var (third, _) = await CreateCourseVersionAsync(_author, courseId, "pl");
        (await LoadCourseVersionAsync(fixture, third)).VersionNo.Should().Be(3);
    }

    [Fact]
    public async Task A_duplicate_is_another_course_whose_first_draft_has_the_same_lessons_under_a_title_that_tells_them_apart()
    {
        var (a, b) = (await ContentAsync("a"), await ContentAsync("b"));
        var (courseId, v1, rowVersion) = await CreateCourseDraftAsync(_author);
        await SaveCourseOkAsync(_author, v1, rowVersion, Publishable(Module("Pierwszy", a, b), Module("Drugi")) with { Summary = "Opis", Experiences = ["mental"] });
        await SetCourseStateAsync(fixture, v1, VersionState.Published);

        var response = await _author.PostAsync($"{Routes.Editorial.CourseVersions}/{v1}/duplicate", null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        var created = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        created.GetProperty("courseId").GetGuid().Should().NotBe(courseId);
        var (source, copy) = (await LoadCourseVersionAsync(fixture, v1), await LoadCourseVersionAsync(fixture, created.GetProperty("versionId").GetGuid()));
        (copy.VersionNo, copy.State, copy.SourceVersionId).Should().Be((1, VersionState.Draft, null));
        (copy.Title, copy.Summary).Should().Be((source.Title + " (kopia)", "Opis"));
        copy.Experiences.Select(e => e.Code.Value).Should().Equal("mental");
        copy.Modules.OrderBy(m => m.Order).Select(m => m.Title).Should().Equal("Pierwszy", "Drugi");
        copy.Modules.OrderBy(m => m.Order).First().Lessons.OrderBy(l => l.Order).Select(l => l.ContentId).Should().Equal(a, b);
        (await _author.PostAsync($"{Routes.Editorial.CourseVersions}/{Guid.NewGuid()}/duplicate", null, Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_deleted_course_waits_in_the_bin_until_somebody_restores_it()
    {
        var (courseId, _, _) = await CreateCourseDraftAsync(_author);
        async Task<List<Guid>> ListedAsync(string query)
            => [.. (await GetJsonAsync(_author, Routes.Editorial.Courses + query)).GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid())];
        async Task<int> InBinAsync() => (await GetJsonAsync(_author, $"{Routes.Editorial.Courses}/counts")).GetProperty("deleted").GetInt32();
        (await _operator.DeleteAsync($"{Routes.Editorial.Courses}/{courseId}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await ListedAsync("")).Should().BeEmpty();
        (await ListedAsync("?deleted=true")).Should().Equal(courseId);
        (await GetJsonAsync(_author, $"{Routes.Editorial.Courses}?deleted=true")).GetProperty("items")[0].GetProperty("versions").GetArrayLength()
            .Should().Be(1, "the bin says what was deleted");
        (await InBinAsync()).Should().Be(1);
        (await _author.PostAsync($"{Routes.Editorial.Courses}/{courseId}/restore", null, Ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden, "restoring takes the right to delete");

        (await _operator.PostAsync($"{Routes.Editorial.Courses}/{courseId}/restore", null, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await ListedAsync("")).Should().Equal(courseId);
        (await ListedAsync("?deleted=true")).Should().BeEmpty();
        (await InBinAsync()).Should().Be(0);
        (await _operator.PostAsync($"{Routes.Editorial.Courses}/{courseId}/restore", null, Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_copy_in_the_same_language_duplicates_everything_but_gets_new_lesson_ids_and_a_minor_change_flag()
    {
        var (a, b) = (await ContentAsync("a"), await ContentAsync("b"));
        var (courseId, v1, rowVersion) = await CreateCourseDraftAsync(_author);
        await SaveCourseOkAsync(_author, v1, rowVersion, Publishable(Module("Pierwszy", a, b), Module("Drugi")) with
        {
            Summary = "Opis", DurationSec = 600, Level = "basic", AgeBand = "18+",
            ReviewDueAt = new DateOnly(2027, 1, 2), Experiences = ["mental", "fizjo"],
        });
        await SetCourseStateAsync(fixture, v1, VersionState.Published);

        var (copyId, _) = await CreateCourseVersionAsync(_author, courseId, "pl", v1);

        var source = await LoadCourseVersionAsync(fixture, v1);
        var copy = await LoadCourseVersionAsync(fixture, copyId);
        copy.VersionNo.Should().Be(2);
        copy.SourceVersionId.Should().BeNull("kopia w tym samym języku dziedziczy źródło oryginału");
        (copy.Title, copy.Summary, copy.DurationSec, copy.Level, copy.AgeBand, copy.ReviewDueAt)
            .Should().Be((source.Title, "Opis", 600, "basic", "18+", new DateOnly(2027, 1, 2)));
        copy.Experiences.Select(e => e.Code.Value).Order().Should().Equal("fizjo", "mental");
        copy.Modules.OrderBy(m => m.Order).Select(m => m.Title).Should().Equal("Pierwszy", "Drugi");
        copy.Modules.OrderBy(m => m.Order).First().Lessons.OrderBy(l => l.Order).Select(l => l.ContentId).Should().Equal(a, b);
        var oldIds = source.Modules.SelectMany(m => m.Lessons).Select(l => l.Id).ToHashSet();
        copy.Modules.SelectMany(m => m.Lessons).Select(l => l.Id).Should().NotIntersectWith(oldIds);
        copy.Modules.Select(m => m.Id).Should().NotIntersectWith(source.Modules.Select(m => m.Id));
    }

    [Fact]
    public async Task A_copy_in_another_language_is_a_translation_with_the_source_and_the_lessons_copied()
    {
        var a = await ContentAsync("a");
        var (courseId, v1, rowVersion) = await CreateCourseDraftAsync(_author);
        await AddTagAsync(fixture, "relaks");
        await SaveCourseOkAsync(_author, v1, rowVersion, Publishable(Module("Pierwszy", a)) with { Tags = ["relaks"] });

        var (translationId, _) = await CreateCourseVersionAsync(_author, courseId, "en", v1);

        var translation = await LoadCourseVersionAsync(fixture, translationId);
        (translation.Language, translation.VersionNo, translation.SourceVersionId).Should().Be(("en", 1, v1));
        translation.Tags.Select(t => t.Code.Value).Should().Equal("relaks");
        translation.Modules.Single().Lessons.Single().ContentId.Should().Be(a);
    }

    [Fact]
    public async Task A_source_version_from_another_course_is_422()
    {
        var (_, foreign, _) = await CreateCourseDraftAsync(_author, "obcy");
        var courseId = await CreateCourseAsync(_author, "wlasny");

        await (await _author.PostAsJsonAsync($"{Routes.Editorial.Courses}/{courseId}/versions", new { language = "pl", fromVersionId = foreign }, Ct))
            .ShouldBeValidationErrorAsync("unknown_version", field: "fromVersionId");
    }

    [Fact]
    public async Task A_translation_goes_stale_when_a_version_of_the_source_language_is_published_later()
    {
        var (courseId, v1, _) = await CreateCourseDraftAsync(_author);
        await SetCourseStateAsync(fixture, v1, VersionState.Published);
        var (translation, _) = await CreateCourseVersionAsync(_author, courseId, "en", v1);
        (await GetJsonAsync(_author, $"{Routes.Editorial.CourseVersions}/{translation}")).GetProperty("isStale").GetBoolean().Should().BeFalse();

        var v2 = await InsertCourseVersionAsync(fixture, courseId, "pl", 2, VersionState.Draft);
        (await GetJsonAsync(_author, $"{Routes.Editorial.CourseVersions}/{translation}")).GetProperty("isStale").GetBoolean().Should().BeFalse("szkic niczego nie zmienia");

        await SetCourseStateAsync(fixture, v2, VersionState.Withdrawn);
        (await GetJsonAsync(_author, $"{Routes.Editorial.CourseVersions}/{translation}")).GetProperty("isStale").GetBoolean().Should().BeTrue();
        var course = await GetJsonAsync(_author, $"{Routes.Editorial.Courses}/{courseId}");
        course.GetProperty("versions").EnumerateArray().Single(v => v.GetProperty("id").GetGuid() == translation)
            .GetProperty("isStale").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task A_translation_of_a_course_confirmed_by_the_editor_is_no_longer_stale()
    {
        var (courseId, v1, _) = await CreateCourseDraftAsync(_author);
        await SetCourseStateAsync(fixture, v1, VersionState.Published);
        var (translation, _) = await CreateCourseVersionAsync(_author, courseId, "en", v1);
        var v2 = await InsertCourseVersionAsync(fixture, courseId, "pl", 2, VersionState.Draft);
        (await ConfirmAsync(v2)).StatusCode.Should().Be(HttpStatusCode.Conflict, "wersja w języku źródłowym nie jest tłumaczeniem");
        await SetCourseStateAsync(fixture, v1, VersionState.Withdrawn);
        await SetCourseStateAsync(fixture, v2, VersionState.Published);
        (await GetJsonAsync(_author, $"{Routes.Editorial.CourseVersions}/{translation}")).GetProperty("isStale").GetBoolean().Should().BeTrue();

        (await ConfirmAsync(translation)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var version = await GetJsonAsync(_author, $"{Routes.Editorial.CourseVersions}/{translation}");
        version.GetProperty("isStale").GetBoolean().Should().BeFalse();
        version.GetProperty("sourceVersionId").GetGuid().Should().Be(v2);
    }

    private Task<HttpResponseMessage> ConfirmAsync(Guid versionId) => _author.PostAsync($"{Routes.Editorial.CourseVersions}/{versionId}/confirm-translation", null, Ct);

    [Fact]
    public async Task Saving_two_modules_with_three_lessons_keeps_the_order()
    {
        var (a, b, c) = (await ContentAsync("a"), await ContentAsync("b"), await ContentAsync("c"));
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_author);

        var saved = await SaveCourseAsync(_author, versionId, rowVersion, CourseCommand("Kurs snu", Module("Wstęp", c, a), Module("Praktyka", b)));

        saved.StatusCode.Should().Be(HttpStatusCode.OK, await saved.Content.ReadAsStringAsync(Ct));
        var json = await saved.Content.ReadFromJsonAsync<JsonElement>(Ct);
        json.GetProperty("rowVersion").GetString().Should().NotBe(rowVersion);
        json.GetProperty("isStale").GetBoolean().Should().BeFalse();
        var version = await LoadCourseVersionAsync(fixture, versionId);
        version.Title.Should().Be("Kurs snu");
        json.GetProperty("rowVersion").GetString().Should().Be(version.RowVersion);
        var modules = version.Modules.OrderBy(m => m.Order).ToList();
        modules.Select(m => m.Title).Should().Equal("Wstęp", "Praktyka");
        modules[0].Lessons.OrderBy(l => l.Order).Select(l => l.ContentId).Should().Equal(c, a);
        modules[1].Lessons.OrderBy(l => l.Order).Select(l => l.ContentId).Should().Equal(b);

        var detail = await GetJsonAsync(_author, $"{Routes.Editorial.CourseVersions}/{versionId}");
        detail.GetProperty("modules").EnumerateArray().Select(m => m.GetProperty("title").GetString()).Should().Equal("Wstęp", "Praktyka");
        detail.GetProperty("modules")[0].GetProperty("lessons").EnumerateArray().Select(l => l.GetProperty("contentId").GetGuid())
            .Should().Equal(c, a);
        detail.GetProperty("rowVersion").GetString().Should().Be(json.GetProperty("rowVersion").GetString());
    }

    [Fact]
    public async Task Saving_replaces_the_scalar_fields_experiences_tags_and_stores_the_review_date()
    {
        await AddTagAsync(fixture, "relaks");
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_author);

        await SaveCourseOkAsync(_author, versionId, rowVersion, CourseCommand("Kurs") with
        {
            Summary = "Opis", DurationSec = 90, Level = "basic", AgeBand = "18+", ReviewDueAt = new DateOnly(2027, 3, 4),
            Experiences = ["fizjo", "mental"], Tags = ["relaks"],
        });

        var version = await LoadCourseVersionAsync(fixture, versionId);
        (version.Summary, version.DurationSec, version.Level, version.AgeBand, version.ReviewDueAt)
            .Should().Be(("Opis", 90, "basic", "18+", new DateOnly(2027, 3, 4)));
        version.Experiences.Select(e => e.Code.Value).Order().Should().Equal("fizjo", "mental");
        version.Tags.Select(t => t.Code.Value).Should().Equal("relaks");

        var rowVersion2 = (await GetJsonAsync(_author, $"{Routes.Editorial.CourseVersions}/{versionId}")).GetProperty("rowVersion").GetString()!;
        await SaveCourseOkAsync(_author, versionId, rowVersion2, CourseCommand("Kurs") with { Experiences = ["mental"] });
        var again = await LoadCourseVersionAsync(fixture, versionId);
        again.Experiences.Select(e => e.Code.Value).Should().Equal("mental");
        again.Tags.Should().BeEmpty();
    }

    [Fact]
    public async Task A_draft_may_be_saved_with_no_modules_and_with_a_module_without_lessons()
    {
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_author);

        var second = await SaveCourseOkAsync(_author, versionId, rowVersion, CourseCommand("Pusty"));
        await SaveCourseOkAsync(_author, versionId, second, CourseCommand("Pusty moduł", Module("Bez lekcji")));

        var version = await LoadCourseVersionAsync(fixture, versionId);
        version.Modules.Single().Lessons.Should().BeEmpty();
    }

    [Fact]
    public async Task Saving_stores_the_body_markdown_with_assigned_ids_and_the_version_is_read_with_computed_blocks_and_text()
    {
        var poradnik = await ContentAsync("poradnik");
        await AddTermAsync(fixture, "melatonina");
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_author);
        var body = $"## O kursie\n\nPoznasz [melatoninę](term:melatonina) i [poradnik](content:{poradnik}).";

        var response = await SaveCourseAsync(_author, versionId, rowVersion, CourseCommand("Kurs") with { BodyMarkdown = body });

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        var saved = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("bodyMarkdown").GetString()!;
        saved.Should().StartWith("## O kursie {#").And.Contain("[melatoninę](term:melatonina)");
        (await LoadCourseVersionAsync(fixture, versionId)).BodyMarkdown.Should().Be(saved);
        (await fixture.WithTestDbAsync(db => db.Database
            .SqlQueryRaw<string>("SELECT cuvex_body_markdown AS Value FROM materials.cuvex_course_version").SingleAsync(Ct))).Should().Be(saved);

        var detail = await GetJsonAsync(_author, $"{Routes.Editorial.CourseVersions}/{versionId}");
        detail.GetProperty("bodyMarkdown").GetString().Should().Be(saved);
        detail.GetProperty("bodyJson").GetString().Should().StartWith("{\"schemaVersion\":1,\"blocks\":[").And.Contain("\"type\":\"heading\"");
        detail.GetProperty("bodyText").GetString().Should().Be("O kursie\nPoznasz melatoninę i poradnik.");
        (detail.GetProperty("bodyFormatVersion").GetInt32(), detail.GetProperty("bodySchemaVersion").GetInt32()).Should().Be((1, 1));
    }

    [Fact]
    public async Task A_body_that_is_invalid_or_points_to_unknown_codes_or_uses_what_a_course_does_not_have_is_422_and_nothing_is_saved()
    {
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_author);
        var before = await SnapshotCourseAsync(versionId);
        Task<HttpResponseMessage> SaveBody(string body) => SaveCourseAsync(_author, versionId, rowVersion, CourseCommand("K") with { BodyMarkdown = body });

        await (await SaveBody("Wstęp.\n\n:::nieznany{#b1}\n:::")).ShouldBeValidationErrorAsync("unknown_block", line: 3);
        await (await SaveBody($"Zobacz [poradnik](content:{Guid.NewGuid()}).")).ShouldBeValidationErrorAsync("unknown_content", line: 1);
        await (await SaveBody("Akapit.\n\nTo [pojęcie](term:nie-ma).")).ShouldBeValidationErrorAsync("unknown_term", line: 3);
        await (await SaveBody("Sen jest ważny [1](cite:z1).")).ShouldBeValidationErrorAsync("unknown_source", line: 1);
        await (await SaveBody(":::checklist{#l1 title=\"Przed snem\"}\n- [ ] Wywietrz {#i1}\n:::")).ShouldBeValidationErrorAsync("not_allowed", field: "bodyMarkdown");

        (await SnapshotCourseAsync(versionId)).Should().Be(before);
    }

    [Fact]
    public async Task A_translation_starts_with_the_body_of_its_source()
    {
        var (courseId, source, rowVersion) = await CreateCourseDraftAsync(_author);
        await SaveCourseOkAsync(_author, source, rowVersion, CourseCommand("Kurs") with { BodyMarkdown = "## Wstęp {#h1}\n\nTreść kursu." });

        var (translation, _) = await CreateCourseVersionAsync(_author, courseId, "en", source);

        (await LoadCourseVersionAsync(fixture, translation)).BodyMarkdown.Should().Be("## Wstęp {#h1}\n\nTreść kursu.");
    }

    [Fact]
    public async Task A_lesson_pointing_to_an_unknown_or_deleted_content_is_422_unknown_content_with_the_field_and_nothing_is_saved()
    {
        var good = await ContentAsync("dobry");
        var deleted = await AddContentAsync(fixture, "usuniety", deleted: true);
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_author);
        var before = await SnapshotCourseAsync(versionId);

        var unknown = await SaveCourseAsync(_author, versionId, rowVersion, CourseCommand("K", Module("M1", good), Module("M2", Guid.NewGuid())));
        var removed = await SaveCourseAsync(_author, versionId, rowVersion, CourseCommand("K", Module("M1", good, deleted)));

        await unknown.ShouldBeValidationErrorAsync("unknown_content", field: "modules[1].lessons[0]");
        await removed.ShouldBeValidationErrorAsync("unknown_content", field: "modules[0].lessons[1]");
        (await SnapshotCourseAsync(versionId)).Should().Be(before);
    }

    [Fact]
    public async Task The_same_content_twice_in_a_course_is_422_duplicate_lesson()
    {
        var (a, b) = (await ContentAsync("a"), await ContentAsync("b"));
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_author);
        var before = await SnapshotCourseAsync(versionId);

        var sameModule = await SaveCourseAsync(_author, versionId, rowVersion, CourseCommand("K", Module("M1", a, b, a)));
        var otherModule = await SaveCourseAsync(_author, versionId, rowVersion, CourseCommand("K", Module("M1", a), Module("M2", b, a)));

        await sameModule.ShouldBeValidationErrorAsync("duplicate_lesson", field: "modules[0].lessons[2]");
        await otherModule.ShouldBeValidationErrorAsync("duplicate_lesson", field: "modules[1].lessons[1]");
        (await SnapshotCourseAsync(versionId)).Should().Be(before);
    }

    [Fact]
    public async Task Field_rules_title_module_titles_experiences_and_tags()
    {
        await AddTagAsync(fixture, "tylko-en", "en");
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_author);

        await (await SaveCourseAsync(_author, versionId, rowVersion, CourseCommand(" "))).ShouldBeValidationErrorAsync("required", field: "title");
        await (await SaveCourseAsync(_author, versionId, rowVersion, CourseCommand(new string('x', 301))))
            .ShouldBeValidationErrorAsync("too_long", field: "title");
        await (await SaveCourseAsync(_author, versionId, rowVersion, CourseCommand("K", Module(" "))))
            .ShouldBeValidationErrorAsync("required", field: "modules[0].title");
        await (await SaveCourseAsync(_author, versionId, rowVersion, CourseCommand("K", Module("M"), Module(new string('x', 301)))))
            .ShouldBeValidationErrorAsync("too_long", field: "modules[1].title");
        await (await SaveCourseAsync(_author, versionId, rowVersion, CourseCommand("K") with { Experiences = ["mental", "nie-ma"] }))
            .ShouldBeValidationErrorAsync("unknown_experience", field: "experiences[1]");
        await (await SaveCourseAsync(_author, versionId, rowVersion, CourseCommand("K") with { Experiences = ["mental", "mental"] }))
            .ShouldBeValidationErrorAsync("duplicate_value", field: "experiences[1]");
        await (await SaveCourseAsync(_author, versionId, rowVersion, CourseCommand("K") with { Tags = ["tylko-en"] }))
            .ShouldBeValidationErrorAsync("unknown_tag", field: "tags[0]");
    }

    [Fact]
    public async Task More_than_50_modules_or_200_lessons_is_422_too_large()
    {
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_author);

        var modules = Enumerable.Range(0, 51).Select(i => Module($"M{i}")).ToArray();
        await (await SaveCourseAsync(_author, versionId, rowVersion, CourseCommand("K", modules)))
            .ShouldBeValidationErrorAsync("too_large", field: "modules");

        var lessons = Enumerable.Range(0, 201).Select(_ => Guid.NewGuid()).ToArray();
        var perModule = new[] { Module("A", lessons[..100]), Module("B", lessons[100..]) };
        await (await SaveCourseAsync(_author, versionId, rowVersion, CourseCommand("K", perModule)))
            .ShouldBeValidationErrorAsync("too_large", field: "lessons");
    }

    [Fact]
    public async Task Exactly_50_modules_and_200_lessons_are_accepted()
    {
        var ids = new List<Guid>();
        for (var i = 0; i < 200; i++)
            ids.Add(await AddContentAsync(fixture, $"c{i}"));
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_author);

        var modules = Enumerable.Range(0, 50).Select(i => Module($"M{i}", ids.Skip(i * 4).Take(4).ToArray())).ToArray();
        await SaveCourseOkAsync(_author, versionId, rowVersion, CourseCommand("K", modules));

        var version = await LoadCourseVersionAsync(fixture, versionId);
        (version.Modules.Count, version.Modules.Sum(m => m.Lessons.Count)).Should().Be((50, 200));
    }

    [Fact]
    public async Task Saving_needs_a_current_if_match_and_a_draft()
    {
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_author);

        await (await SaveCourseAsync(_author, versionId, null, CourseCommand())).ShouldBeProblemAsync((HttpStatusCode)428, "if_match_required");
        await (await SaveCourseAsync(_author, versionId, "to nie base64!", CourseCommand())).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_if_match");
        var next = await SaveCourseOkAsync(_author, versionId, rowVersion, CourseCommand("Jeden"));
        await (await SaveCourseAsync(_author, versionId, rowVersion, CourseCommand("Dwa"))).ShouldBeProblemAsync(HttpStatusCode.Conflict, "concurrency_conflict");
        (await SaveCourseAsync(_author, versionId, $"\"{next}\"", CourseCommand("Trzy"))).StatusCode.Should().Be(HttpStatusCode.OK);

        await SetCourseStateAsync(fixture, versionId, VersionState.InReview);
        var current = (await GetJsonAsync(_author, $"{Routes.Editorial.CourseVersions}/{versionId}")).GetProperty("rowVersion").GetString();
        await (await SaveCourseAsync(_author, versionId, current, CourseCommand("Cztery"))).ShouldBeProblemAsync(HttpStatusCode.Conflict, "version_not_editable");
        (await LoadCourseVersionAsync(fixture, versionId)).Title.Should().Be("Trzy");
    }

    [Fact]
    public async Task Saving_is_for_authors_and_unknown_versions_are_404()
    {
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_author);

        (await SaveCourseAsync(_reviewer, versionId, rowVersion, CourseCommand())).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await (await SaveCourseAsync(_author, Guid.NewGuid(), rowVersion, CourseCommand())).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await _author.GetAsync($"{Routes.Editorial.CourseVersions}/{Guid.NewGuid()}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        (await _reviewer.GetAsync($"{Routes.Editorial.CourseVersions}/{versionId}", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_lesson_keeps_its_id_while_it_stays_in_the_same_module_and_gets_a_new_one_when_moved()
    {
        var (a, b, c, d) = (await ContentAsync("a"), await ContentAsync("b"), await ContentAsync("c"), await ContentAsync("d"));
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_author);
        rowVersion = await SaveCourseOkAsync(_author, versionId, rowVersion, CourseCommand("K", Module("M1", a, b), Module("M2", c)));
        var first = await LessonIdsAsync(versionId);

        rowVersion = await SaveCourseOkAsync(_author, versionId, rowVersion, CourseCommand("K", Module("M1 nowy", b, a), Module("M2", c, d)));
        var second = await LessonIdsAsync(versionId);
        second[a].Should().Be(first[a]);
        second[b].Should().Be(first[b]);
        second[c].Should().Be(first[c]);
        second.Should().ContainKey(d);
        var orders = (await LoadCourseVersionAsync(fixture, versionId)).Modules.OrderBy(m => m.Order).First().Lessons.OrderBy(l => l.Order).Select(l => l.ContentId);
        orders.Should().Equal(b, a);

        await SaveCourseOkAsync(_author, versionId, rowVersion, CourseCommand("K", Module("M1 nowy", b), Module("M2", c, d, a)));
        var third = await LessonIdsAsync(versionId);
        third[a].Should().NotBe(second[a]);
        third[b].Should().Be(second[b]);
        third[c].Should().Be(second[c]);
        third[d].Should().Be(second[d]);
    }

    [Fact]
    public async Task A_lesson_removed_and_added_back_in_a_later_save_gets_a_new_id_and_a_removed_module_takes_its_lessons()
    {
        var (a, b) = (await ContentAsync("a"), await ContentAsync("b"));
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_author);
        rowVersion = await SaveCourseOkAsync(_author, versionId, rowVersion, CourseCommand("K", Module("M1", a), Module("M2", b)));
        var first = await LessonIdsAsync(versionId);

        rowVersion = await SaveCourseOkAsync(_author, versionId, rowVersion, CourseCommand("K", Module("M1")));
        (await LessonIdsAsync(versionId)).Should().BeEmpty();
        (await LoadCourseVersionAsync(fixture, versionId)).Modules.Should().HaveCount(1);

        await SaveCourseOkAsync(_author, versionId, rowVersion, CourseCommand("K", Module("M1", a)));
        (await LessonIdsAsync(versionId))[a].Should().NotBe(first[a]);
    }

    private async Task<Dictionary<Guid, Guid>> LessonIdsAsync(Guid versionId)
        => (await LoadCourseVersionAsync(fixture, versionId)).Modules.SelectMany(m => m.Lessons).ToDictionary(l => l.ContentId, l => l.Id);

    private async Task<string> SnapshotCourseAsync(Guid versionId)
    {
        var v = await LoadCourseVersionAsync(fixture, versionId);
        var course = await fixture.WithTestDbAsync(db => db.Courses.AsNoTracking().SingleAsync(c => c.Id == CourseId.From(v.CourseId), Ct));
        return JsonSerializer.Serialize(new
        {
            v.Title, v.BodyMarkdown, RowVersion = v.RowVersion, course.UpdatedAt,
            Experiences = v.Experiences.Select(e => e.Code).Order(),
            Modules = v.Modules.OrderBy(m => m.Order).Select(m => new { m.Id, m.Title, Lessons = m.Lessons.OrderBy(l => l.Order).Select(l => $"{l.Id}/{l.ContentId}") }),
        });
    }

    [Fact]
    public async Task A_course_is_read_with_its_versions_and_unknown_or_deleted_ones_are_404()
    {
        var (courseId, pl, _) = await CreateCourseDraftAsync(_author, "kurs-snu");
        var (en, _) = await CreateCourseVersionAsync(_author, courseId, "en");

        var json = await GetJsonAsync(_reviewer, $"{Routes.Editorial.Courses}/{courseId}");

        json.GetProperty("id").GetGuid().Should().Be(courseId);
        var versions = json.GetProperty("versions").EnumerateArray().ToList();
        versions.Select(v => (v.GetProperty("language").GetString(), v.GetProperty("state").GetString())).Should().Equal(("en", "draft"), ("pl", "draft"));
        versions.Select(v => v.GetProperty("id").GetGuid()).Should().Equal(en, pl);
        await (await _reviewer.GetAsync($"{Routes.Editorial.Courses}/{Guid.NewGuid()}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task The_course_list_filters_by_state_language_and_text_and_pages_by_cursor()
    {
        var (c1, v1, _) = await CreateCourseDraftAsync(_author, "sen-kurs");
        await SaveCourseOkAsync(_author, v1, (await GetJsonAsync(_author, $"{Routes.Editorial.CourseVersions}/{v1}")).GetProperty("rowVersion").GetString()!, CourseCommand("Higiena snu"));
        var (c2, v2, _) = await CreateCourseDraftAsync(_author, "ruch", "en");
        await SetCourseStateAsync(fixture, v2, VersionState.Published);
        var (c3, _, _) = await CreateCourseDraftAsync(_author, "inny");

        Guid[] Ids(JsonElement json) => [.. json.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid())];

        Ids(await GetJsonAsync(_reviewer, Routes.Editorial.Courses)).Should().Equal(c3, c2, c1);
        Ids(await GetJsonAsync(_reviewer, $"{Routes.Editorial.Courses}?state=published")).Should().Equal(c2);
        Ids(await GetJsonAsync(_reviewer, $"{Routes.Editorial.Courses}?language=en")).Should().Equal(c2);
        Ids(await GetJsonAsync(_reviewer, $"{Routes.Editorial.Courses}?q=higiena")).Should().Equal(c1);

        var page1 = await GetJsonAsync(_reviewer, $"{Routes.Editorial.Courses}?limit=2");
        Ids(page1).Should().Equal(c3, c2);
        var cursor = page1.GetProperty("nextCursor").GetString();
        var page2 = await GetJsonAsync(_reviewer, $"{Routes.Editorial.Courses}?limit=2&cursor={Uri.EscapeDataString(cursor!)}");
        Ids(page2).Should().Equal(c1);
        page2.GetProperty("nextCursor").ValueKind.Should().Be(JsonValueKind.Null);
        page1.GetProperty("items")[0].GetProperty("versions").EnumerateArray().Should().HaveCount(1);

        await (await _reviewer.GetAsync($"{Routes.Editorial.Courses}?cursor=%%%", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_cursor");
        await (await _reviewer.GetAsync($"{Routes.Editorial.Courses}?state=nope", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_parameter");
        await (await _reviewer.GetAsync($"{Routes.Editorial.Courses}?limit=0", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_parameter");
    }
}
