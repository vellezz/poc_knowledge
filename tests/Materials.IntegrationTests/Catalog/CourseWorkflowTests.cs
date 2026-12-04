using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Materials.Contracts;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.Courses;
using Materials.Domain.Workflow;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.IntegrationTests.Catalog.AdminApi;
using static Materials.IntegrationTests.Catalog.CourseApi;

namespace Materials.IntegrationTests.Catalog;

[Collection("app")]
public class CourseWorkflowTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _author = fixture.CreateClient(TestIdentity.Admin("author", "autor-1"));
    private readonly HttpClient _reviewer = fixture.CreateClient(TestIdentity.Admin("reviewer", "recenzent-1"));
    private readonly HttpClient _editor = fixture.CreateClient(TestIdentity.Admin("editor", "redaktor-1"));
    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _author.Dispose();
        _reviewer.Dispose();
        _editor.Dispose();
        _operator.Dispose();
        return ValueTask.CompletedTask;
    }

    private HttpClient ClientFor(string role) => role switch
    {
        "author" => _author,
        "reviewer" => _reviewer,
        "editor" => _editor,
        "operator" => _operator,
        _ => throw new ArgumentOutOfRangeException(nameof(role)),
    };

    private async Task<(Guid CourseId, Guid VersionId)> DraftAsync(string slug, string language, params Guid[] lessons)
    {
        var (courseId, versionId, rowVersion) = await CreateCourseDraftAsync(_author, slug, language);
        await SaveCourseOkAsync(_author, versionId, rowVersion, Publishable(Module("Moduł", lessons)));
        return (courseId, versionId);
    }

    private async Task<(Guid CourseId, Guid VersionId)> ApprovedAsync(string slug, string language, params Guid[] lessons)
    {
        var (courseId, versionId) = await DraftAsync(slug, language, lessons);
        await CourseThroughAsync(_operator, versionId, "approved");
        return (courseId, versionId);
    }

    private async Task<(Guid CourseId, Guid VersionId)> PublishedAsync(string slug, string language, params Guid[] lessons)
    {
        var (courseId, versionId) = await DraftAsync(slug, language, lessons);
        await CourseThroughAsync(_operator, versionId);
        return (courseId, versionId);
    }

    private Task<Guid> LessonContentAsync(string slug, string language = "pl") => PublishedContentAsync(_operator, slug, language);

    [Fact]
    public async Task The_full_path_writes_three_log_rows_sets_PublishedAt_and_one_CoursePublished()
    {
        var content = await LessonContentAsync("lekcja");
        var (courseId, versionId) = await DraftAsync("kurs", "pl", content);

        await CourseTransitionOkAsync(_author, versionId, "in_review");
        await CourseTransitionOkAsync(_reviewer, versionId, "approved");
        var published = await CourseTransitionOkAsync(_editor, versionId, "published", "gotowe");

        published.GetProperty("state").GetString().Should().Be("published");
        var logs = await CourseLogsAsync(fixture, versionId);
        logs.Select(l => (l.FromState, l.ToState, l.UserId)).Should().Equal(
            (VersionState.Draft, VersionState.InReview, "autor-1"),
            (VersionState.InReview, VersionState.Approved, "recenzent-1"),
            (VersionState.Approved, VersionState.Published, "redaktor-1"));
        logs[2].Comment.Should().Be("gotowe");
        var version = await LoadCourseVersionAsync(fixture, versionId);
        version.State.Should().Be(VersionState.Published);
        version.PublishedAt!.Value.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
        published.GetProperty("rowVersion").GetString().Should().Be(version.RowVersion);

        var events = await OutboxAsync<CoursePublished>(fixture);
        var published1 = events.Should().ContainSingle().Subject;
        (published1.CourseId, published1.Slug, published1.CourseVersionId, published1.Language, published1.IsMajorChange)
            .Should().Be((courseId, "kurs", versionId, "pl", false));
        published1.Experiences.Should().Equal("mental");
        published1.Tags.Should().BeEmpty();
        published1.EventId.Should().NotBeEmpty();
        published1.OccurredAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task The_published_event_carries_tags_and_the_major_change_flag()
    {
        await AddTagAsync(fixture, "relaks");
        await AddTagAsync(fixture, "sen");
        var content = await LessonContentAsync("lekcja");
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_author);
        await SaveCourseOkAsync(_author, versionId, rowVersion, Publishable(Module("M", content)) with
        {
            Tags = ["sen", "relaks"], Experiences = ["mental", "fizjo"], IsMajorChange = true,
        });

        await CourseThroughAsync(_operator, versionId);

        var published = (await OutboxAsync<CoursePublished>(fixture)).Single();
        published.Tags.Should().Equal("relaks", "sen");
        published.Experiences.Should().Equal("fizjo", "mental");
        published.IsMajorChange.Should().BeTrue();
    }

    [Fact]
    public async Task The_workflow_log_endpoint_lists_course_entries_for_any_panel_role()
    {
        var (_, versionId) = await DraftAsync("kurs", "pl");
        await CourseTransitionOkAsync(_author, versionId, "in_review", "do oceny");

        var json = await GetJsonAsync(_reviewer, $"{Routes.Editorial.CourseVersions}/{versionId}/workflow-log");

        var items = json.GetProperty("items").EnumerateArray().ToList();
        items.Select(i => (i.GetProperty("fromState").ValueKind, i.GetProperty("toState").GetString()))
            .Should().Equal((JsonValueKind.Null, "draft"), (JsonValueKind.String, "in_review"));
        items[1].GetProperty("userId").GetString().Should().Be("autor-1");
        items[1].GetProperty("comment").GetString().Should().Be("do oceny");
        await (await _reviewer.GetAsync($"{Routes.Editorial.CourseVersions}/{Guid.NewGuid()}/workflow-log", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task A_content_version_id_is_not_a_course_version_id()
    {
        var (_, contentVersion, _) = await CreateDraftAsync(_author);

        (await CourseTransitionAsync(_operator, contentVersion, "in_review")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _operator.GetAsync($"{Routes.Editorial.CourseVersions}/{contentVersion}/workflow-log", Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("draft", "in_review", "author", 200)]
    [InlineData("draft", "in_review", "editor", 200)]
    [InlineData("draft", "in_review", "reviewer", 403)]
    [InlineData("in_review", "approved", "reviewer", 200)]
    [InlineData("in_review", "approved", "operator", 200)]
    [InlineData("in_review", "approved", "author", 403)]
    [InlineData("in_review", "draft", "reviewer", 200)]
    [InlineData("in_review", "draft", "editor", 403)]
    [InlineData("approved", "published", "editor", 200)]
    [InlineData("approved", "published", "operator", 200)]
    [InlineData("approved", "published", "author", 403)]
    [InlineData("approved", "published", "reviewer", 403)]
    [InlineData("approved", "draft", "editor", 200)]
    [InlineData("approved", "draft", "author", 403)]
    [InlineData("published", "withdrawn", "editor", 200)]
    [InlineData("published", "withdrawn", "author", 403)]
    [InlineData("draft", "published", "operator", 409)]
    [InlineData("draft", "approved", "operator", 409)]
    [InlineData("in_review", "published", "operator", 409)]
    [InlineData("published", "draft", "operator", 409)]
    [InlineData("withdrawn", "draft", "operator", 409)]
    [InlineData("withdrawn", "published", "operator", 409)]
    public async Task The_same_transition_table_and_roles_apply_to_course_versions(string from, string to, string role, int expected)
    {
        var content = await LessonContentAsync("lekcja");
        var (_, versionId) = await DraftAsync("kurs", "pl", content);
        await SetCourseStateAsync(fixture, versionId, Enum.Parse<VersionState>(from.Replace("_", string.Empty), ignoreCase: true));

        var response = await CourseTransitionAsync(ClientFor(role), versionId, to, comment: "komentarz");

        ((int)response.StatusCode).Should().Be(expected, await response.Content.ReadAsStringAsync(Ct));
        if (expected == 409)
            await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "invalid_transition");
    }

    [Fact]
    public async Task Rejecting_needs_a_comment_which_is_stored_and_cleared_on_the_next_submission()
    {
        var (_, versionId) = await DraftAsync("kurs", "pl");
        await CourseTransitionOkAsync(_author, versionId, "in_review");

        await (await CourseTransitionAsync(_reviewer, versionId, "draft", " ")).ShouldBeValidationErrorAsync("required", field: "comment");
        await CourseTransitionOkAsync(_reviewer, versionId, "draft", "Dopisz opis.");

        (await LoadCourseVersionAsync(fixture, versionId)).ReviewComment.Should().Be("Dopisz opis.");
        (await CourseLogsAsync(fixture, versionId)).Last().Comment.Should().Be("Dopisz opis.");
        (await GetJsonAsync(_author, $"{Routes.Editorial.CourseVersions}/{versionId}")).GetProperty("reviewComment").GetString().Should().Be("Dopisz opis.");

        await CourseTransitionOkAsync(_author, versionId, "in_review");
        (await LoadCourseVersionAsync(fixture, versionId)).ReviewComment.Should().BeNull();
        await (await VersionWorkflow.PostAsync(_author, Routes.Editorial.CourseVersions, versionId, "nie-ma")).ShouldBeValidationErrorAsync("invalid_value", field: "action");
    }

    [Fact]
    public async Task Publishing_without_an_experience_is_409_experience_required_before_the_other_guards()
    {
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_author);
        await SaveCourseOkAsync(_author, versionId, rowVersion, CourseCommand("Kurs"));
        await CourseThroughAsync(_operator, versionId, "approved");

        await (await CourseTransitionAsync(_editor, versionId, "published")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "experience_required");

        (await CourseStateAsync(fixture, versionId)).Should().Be(VersionState.Approved);
        (await OutboxAsync<CoursePublished>(fixture)).Should().BeEmpty();
        (await CourseLogsAsync(fixture, versionId)).Should().HaveCount(2);
    }

    [Fact]
    public async Task Publishing_a_course_whose_body_points_to_a_term_deleted_since_the_save_is_409_broken_reference()
    {
        var lesson = await LessonContentAsync("lekcja");
        await AddTermAsync(fixture, "melatonina");
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_author);
        await SaveCourseOkAsync(_author, versionId, rowVersion, Publishable(Module("Moduł", lesson)) with { BodyMarkdown = "O [melatoninie](term:melatonina)." });
        await CourseThroughAsync(_operator, versionId, "approved");
        await fixture.WithTestDbAsync(db => db.Terms.ExecuteDeleteAsync(Ct));

        var refused = await (await CourseTransitionAsync(_editor, versionId, "published")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "broken_reference");

        refused.GetProperty("errors").EnumerateArray().Select(e => (e.GetProperty("code").GetString(), e.GetProperty("line").GetInt32()))
            .Should().Equal(("unknown_term", 1));
        (await CourseStateAsync(fixture, versionId)).Should().Be(VersionState.Approved);
        (await OutboxAsync<CoursePublished>(fixture)).Should().BeEmpty();
    }

    [Fact]
    public async Task A_course_without_lessons_cannot_be_published_neither_with_no_modules_nor_with_an_empty_module()
    {
        var content = await LessonContentAsync("lekcja");
        var (_, none, rowNone) = await CreateCourseDraftAsync(_author, "bez-modulow");
        await SaveCourseOkAsync(_author, none, rowNone, Publishable());
        var (_, emptyModule, rowEmpty) = await CreateCourseDraftAsync(_author, "pusty-modul");
        await SaveCourseOkAsync(_author, emptyModule, rowEmpty, Publishable(Module("Pełny", content), Module("Pusty")));
        await CourseThroughAsync(_operator, none, "approved");
        await CourseThroughAsync(_operator, emptyModule, "approved");

        await (await CourseTransitionAsync(_editor, none, "published")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "lessons_required");
        await (await CourseTransitionAsync(_editor, emptyModule, "published")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "lessons_required");

        (await CourseStateAsync(fixture, none)).Should().Be(VersionState.Approved);
        (await CourseStateAsync(fixture, emptyModule)).Should().Be(VersionState.Approved);
    }

    [Fact]
    public async Task Publishing_an_english_course_with_a_lesson_lacking_an_english_version_is_409_with_the_content_ids_and_passes_after_it_is_published()
    {
        var (ready, missing) = (await LessonContentAsync("gotowa", "en"), await LessonContentAsync("brak-en", "pl"));
        var (_, versionId) = await ApprovedAsync("kurs", "en", ready, missing);

        var response = await CourseTransitionAsync(_editor, versionId, "published");

        var json = await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "lesson_not_published");
        json.GetProperty("contentIds").EnumerateArray().Select(e => e.GetGuid()).Should().Equal(missing);
        (await CourseStateAsync(fixture, versionId)).Should().Be(VersionState.Approved);
        (await OutboxAsync<CoursePublished>(fixture)).Should().BeEmpty();

        await PublishContentVersionAsync(_operator, missing, "en");
        await CourseTransitionOkAsync(_editor, versionId, "published");

        (await CourseStateAsync(fixture, versionId)).Should().Be(VersionState.Published);
        (await OutboxAsync<CoursePublished>(fixture)).Should().ContainSingle().Which.Language.Should().Be("en");
    }

    [Fact]
    public async Task All_offending_lessons_are_listed_including_unpublished_and_deleted_contents()
    {
        var published = await LessonContentAsync("opublikowana");
        var draftOnly = await CreateContentAsync(_author, "szkic");
        await CreateVersionAsync(_author, draftOnly, "pl");
        var withdrawn = await LessonContentAsync("wycofana");
        var withdrawnVersion = (await fixture.WithTestDbAsync(db => db.ContentVersions.Where(v => v.ContentId == ContentId.From(withdrawn)).Select(v => v.Id).SingleAsync(Ct))).Value;
        await (await VersionWorkflow.TransitionAsync(_operator, withdrawnVersion, "withdrawn")).ShouldBeOkAsync();
        var (_, versionId) = await ApprovedAsync("kurs", "pl", published, draftOnly, withdrawn);
        var deleted = await AddContentAsync(fixture, "usuniety");
        await fixture.WithTestDbAsync(db => db.Database.ExecuteSqlAsync(
            $"INSERT INTO [materials].[lesso_lesson] ([lesso_id], [cumod_id], [lesso_order], [contx_id]) SELECT {Guid.NewGuid()}, MIN([cumod_id]), 9, {deleted} FROM [materials].[cumod_course_module] WHERE [cuvex_id] = {versionId}", Ct));
        await fixture.WithTestDbAsync(db => db.Contents.Where(c => c.Id == ContentId.From(deleted)).ExecuteUpdateAsync(s => s.SetProperty(c => c.IsDeleted, true), Ct));

        var json = await (await CourseTransitionAsync(_editor, versionId, "published")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "lesson_not_published");

        json.GetProperty("contentIds").EnumerateArray().Select(e => e.GetGuid()).Order()
            .Should().Equal(new[] { draftOnly, withdrawn, deleted }.Order());
    }

    [Fact]
    public async Task Publishing_a_new_version_supersedes_the_previous_one_without_CourseWithdrawn()
    {
        var content = await LessonContentAsync("lekcja");
        var (courseId, first) = await PublishedAsync("kurs", "pl", content);
        var (second, rowVersion) = await CreateCourseVersionAsync(_author, courseId, "pl", first);
        await SaveCourseOkAsync(_author, second, rowVersion, Publishable(Module("Nowy", content)));
        var english = await InsertCourseVersionAsync(fixture, courseId, "en", 1, VersionState.Published, content);

        await CourseThroughAsync(_operator, second);

        (await CourseStateAsync(fixture, first)).Should().Be(VersionState.Withdrawn);
        (await CourseStateAsync(fixture, second)).Should().Be(VersionState.Published);
        (await CourseStateAsync(fixture, english)).Should().Be(VersionState.Published, "inny język nietknięty");
        var firstLogs = await CourseLogsAsync(fixture, first);
        firstLogs.Last().Should().Match<WorkflowLogEntry>(l => l.FromState == VersionState.Published && l.ToState == VersionState.Withdrawn && l.Comment == "superseded");
        (await OutboxAsync<CourseWithdrawn>(fixture)).Should().BeEmpty();
        (await OutboxAsync<CoursePublished>(fixture)).Select(e => e.CourseVersionId).Should().Equal(first, second);
    }

    [Fact]
    public async Task An_explicit_withdrawal_writes_CourseWithdrawn_and_a_withdrawn_version_is_final()
    {
        var content = await LessonContentAsync("lekcja");
        var (courseId, versionId) = await PublishedAsync("kurs", "pl", content);

        await CourseTransitionOkAsync(_editor, versionId, "withdrawn", "błąd");

        (await CourseStateAsync(fixture, versionId)).Should().Be(VersionState.Withdrawn);
        var withdrawn = (await OutboxAsync<CourseWithdrawn>(fixture)).Should().ContainSingle().Subject;
        (withdrawn.CourseId, withdrawn.Slug, withdrawn.CourseVersionId, withdrawn.Language).Should().Be((courseId, "kurs", versionId, "pl"));
        foreach (var to in new[] { "draft", "in_review", "approved", "published" })
            await (await CourseTransitionAsync(_operator, versionId, to)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "invalid_transition");
    }

    [Fact]
    public async Task Parallel_publications_of_a_course_line_leave_exactly_one_published_version()
    {
        var content = await LessonContentAsync("lekcja");
        var (courseId, first) = await ApprovedAsync("kurs", "pl", content);
        var second = await InsertCourseVersionAsync(fixture, courseId, "pl", 2, VersionState.Approved, content);

        var responses = await Task.WhenAll(CourseTransitionAsync(_editor, first, "published"), CourseTransitionAsync(_operator, second, "published"));

        responses.Select(r => r.StatusCode).Should().OnlyContain(s => s == HttpStatusCode.OK || s == HttpStatusCode.Conflict);
        responses.Should().Contain(r => r.StatusCode == HttpStatusCode.OK);
        var published = await fixture.WithTestDbAsync(db => db.CourseVersions
            .Where(v => v.CourseId == CourseId.From(courseId) && v.State == VersionState.Published).Select(v => v.Id).ToListAsync(Ct));
        published.Should().HaveCount(1);
        (await OutboxAsync<CoursePublished>(fixture)).Should().HaveCount(responses.Count(r => r.StatusCode == HttpStatusCode.OK));
    }

    [Fact]
    public async Task Deleting_a_course_withdraws_published_versions_per_language_and_leaves_the_rest()
    {
        var (pl, en) = (await LessonContentAsync("lekcja-pl"), await LessonContentAsync("lekcja-en", "en"));
        var (courseId, published) = await PublishedAsync("kurs", "pl", pl);
        var (englishId, englishRow) = await CreateCourseVersionAsync(_author, courseId, "en");
        await SaveCourseOkAsync(_author, englishId, englishRow, Publishable(Module("M", en)));
        await CourseThroughAsync(_operator, englishId);
        var (nextId, nextRow) = await CreateCourseVersionAsync(_author, courseId, "pl", published);
        await SaveCourseOkAsync(_author, nextId, nextRow, Publishable(Module("M", pl)));
        var events = (await OutboxAsync<CourseWithdrawn>(fixture)).Count;

        var response = await _operator.DeleteAsync($"{Routes.Editorial.Courses}/{courseId}", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var course = await fixture.WithTestDbAsync(db => db.Courses.IgnoreQueryFilters().AsNoTracking().SingleAsync(c => c.Id == CourseId.From(courseId), Ct));
        course.IsDeleted.Should().BeTrue();
        (await CourseStateAsync(fixture, published)).Should().Be(VersionState.Withdrawn);
        (await CourseStateAsync(fixture, englishId)).Should().Be(VersionState.Withdrawn);
        (await CourseStateAsync(fixture, nextId)).Should().Be(VersionState.Draft);
        (await CourseLogsAsync(fixture, published)).Last().Comment.Should().Be("deleted");
        (await CourseLogsAsync(fixture, nextId)).Should().BeEmpty();
        var withdrawn = await OutboxAsync<CourseWithdrawn>(fixture);
        withdrawn.Should().HaveCount(events + 2);
        withdrawn.Select(w => (w.Language, w.CourseVersionId)).Should().BeEquivalentTo([("pl", published), ("en", englishId)]);
        withdrawn.Should().OnlyContain(w => w.CourseId == courseId && w.Slug == "kurs");
    }

    [Fact]
    public async Task Deleting_needs_the_operator_and_an_existing_course_and_a_deleted_one_is_gone_everywhere()
    {
        var content = await LessonContentAsync("lekcja");
        var (courseId, versionId) = await PublishedAsync("kurs", "pl", content);

        (await _editor.DeleteAsync($"{Routes.Editorial.Courses}/{courseId}", Ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await CourseStateAsync(fixture, versionId)).Should().Be(VersionState.Published);
        (await _operator.DeleteAsync($"{Routes.Editorial.Courses}/{courseId}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        await (await _operator.DeleteAsync($"{Routes.Editorial.Courses}/{courseId}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await _operator.DeleteAsync($"{Routes.Editorial.Courses}/{Guid.NewGuid()}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await _operator.GetAsync($"{Routes.Editorial.Courses}/{courseId}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await _operator.GetAsync($"{Routes.Editorial.CourseVersions}/{versionId}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await _operator.GetAsync($"{Routes.Editorial.CourseVersions}/{versionId}/workflow-log", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await SaveCourseAsync(_author, versionId, "AAAAAAAAB9E=", CourseCommand())).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await CourseTransitionAsync(_operator, versionId, "withdrawn")).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await _author.PostAsJsonAsync($"{Routes.Editorial.Courses}/{courseId}/versions", new { language = "en" }, Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        (await _operator.PostAsJsonAsync(Routes.Editorial.Courses, new { slug = "kurs" }, Ct)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        var list = await GetJsonAsync(_operator, Routes.Editorial.Courses);
        list.GetProperty("items").EnumerateArray().Should().BeEmpty();
    }

    [Fact]
    public async Task A_content_used_by_a_live_course_cannot_be_deleted_until_the_course_is_deleted()
    {
        var content = await LessonContentAsync("lekcja");
        var (courseId, _) = await PublishedAsync("kurs", "pl", content);

        var blocked = await _operator.DeleteAsync($"{Routes.Editorial.Contents}/{content}", Ct);
        var json = await blocked.ShouldBeProblemAsync(HttpStatusCode.Conflict, "used_in_course");
        json.GetProperty("courseIds").EnumerateArray().Select(c => c.GetGuid()).Should().Equal(courseId);

        (await _operator.DeleteAsync($"{Routes.Editorial.Courses}/{courseId}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await _operator.DeleteAsync($"{Routes.Editorial.Contents}/{content}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task A_content_can_be_deleted_once_the_course_versions_using_it_are_withdrawn()
    {
        var content = await LessonContentAsync("lekcja");
        var (_, versionId) = await PublishedAsync("kurs", "pl", content);
        await ((await _operator.DeleteAsync($"{Routes.Editorial.Contents}/{content}", Ct))).ShouldBeProblemAsync(HttpStatusCode.Conflict, "used_in_course");

        await CourseTransitionOkAsync(_editor, versionId, "withdrawn");

        (await _operator.DeleteAsync($"{Routes.Editorial.Contents}/{content}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Withdrawing_a_lessons_published_version_is_allowed_and_the_course_stays_published()
    {
        var content = await LessonContentAsync("lekcja");
        var (_, versionId) = await PublishedAsync("kurs", "pl", content);
        var contentVersion = (await fixture.WithTestDbAsync(db => db.ContentVersions.Where(v => v.ContentId == ContentId.From(content)).Select(v => v.Id).SingleAsync(Ct))).Value;

        var response = await VersionWorkflow.TransitionAsync(_editor, contentVersion, "withdrawn");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await CourseStateAsync(fixture, versionId)).Should().Be(VersionState.Published);
        (await LoadCourseVersionAsync(fixture, versionId)).Modules.Single().Lessons.Single().ContentId.Should().Be(content);
    }
}

internal static class ResponseAssertions
{
    public static async Task ShouldBeOkAsync(this HttpResponseMessage response)
        => response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(AdminApi.Ct));
}
