using System.Net;
using Materials.Catalog.Application.Courses;
using Materials.Catalog.Application.Workflow;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Contracts;
using Materials.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.Tests.Integration.Catalog.AdminApi;
using static Materials.Tests.Integration.Catalog.CourseApi;
using static Materials.Tests.Integration.Catalog.RaceHarness;

namespace Materials.Tests.Integration.Catalog;

/// <summary>Wyścigi zapisu i publikacji wersji kursu — także deterministycznie, przez bramkę w interceptorze EF.</summary>
[Collection("app")]
public class CourseConcurrencyTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _author = fixture.CreateClient(TestIdentity.Admin("author", "autor-1"));
    private readonly HttpClient _editor = fixture.CreateClient(TestIdentity.Admin("editor", "redaktor-1"));
    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));

    public async ValueTask InitializeAsync()
    {
        await fixture.ResetAsync();
        await AddTagAsync(fixture, "a");
        await AddTagAsync(fixture, "b");
    }

    public ValueTask DisposeAsync()
    {
        _author.Dispose();
        _editor.Dispose();
        _operator.Dispose();
        return ValueTask.CompletedTask;
    }

    private static SaveCourseVersionCommand CommandFor(string who) => CourseCommand($"Kurs {who}") with { Tags = [who] };

    [Fact]
    public async Task Two_parallel_saves_with_the_same_if_match_give_one_success_and_one_409()
    {
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_author);

        var responses = await Task.WhenAll(
            SaveCourseAsync(_author, versionId, rowVersion, CommandFor("a")),
            SaveCourseAsync(_author, versionId, rowVersion, CommandFor("b")));

        responses.Select(r => r.StatusCode).Order().Should().Equal(HttpStatusCode.OK, HttpStatusCode.Conflict);
        await responses.Single(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBeProblemAsync(HttpStatusCode.Conflict, "concurrency_conflict");
        var version = await LoadCourseVersionAsync(fixture, versionId);
        version.Tags.Should().ContainSingle();
        version.Title.Should().Be($"Kurs {version.Tags.Single().TagCode}", "zapis jest całościowy, nie mieszany");
    }

    [Fact]
    public async Task A_save_that_passed_the_in_memory_check_before_a_competing_commit_is_rejected_by_the_row_claim()
    {
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_author);
        var gate = new PauseBeforeFirstUpdate();
        await using var write = CatalogWriteSide.Create(fixture, gate);
        var service = write.CourseVersions;

        var saveB = Task.Run(() => service.SaveAsync(versionId, Convert.FromBase64String(rowVersion), CommandFor("b"), "b", Ct), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        var responseA = await SaveCourseAsync(_author, versionId, rowVersion, CommandFor("a"));
        responseA.StatusCode.Should().Be(HttpStatusCode.OK);

        gate.Release.SetResult();
        var resultB = await saveB.WaitAsync(GateTimeout, Ct);

        resultB.IsSuccess.Should().BeFalse();
        resultB.Failure!.Code.Should().Be("concurrency_conflict");
        var version = await LoadCourseVersionAsync(fixture, versionId);
        version.Title.Should().Be("Kurs a");
        version.Tags.Select(t => t.TagCode).Should().Equal("a");
    }

    [Fact]
    public async Task A_publication_that_loses_to_the_unique_index_after_a_competing_commit_is_409_concurrency_conflict()
    {
        var content = await PublishedContentAsync(_operator, "lekcja");
        var (courseId, first, rowFirst) = await CreateCourseDraftAsync(_author);
        await SaveCourseOkAsync(_author, first, rowFirst, Publishable(Module("M", content)));
        await CourseThroughAsync(_operator, first, "approved");
        var second = await InsertCourseVersionAsync(fixture, courseId, "pl", 2, VersionState.Approved, content);
        var gate = new PauseBeforeFirstUpdate();
        await using var write = CatalogWriteSide.Create(fixture, gate);
        var service = write.Workflow;

        var publishB = Task.Run(() => service.TransitionCourseAsync(second, VersionState.Published, null, "redaktor-b", "editor", Ct), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        await CourseTransitionOkAsync(_editor, first, "published");

        gate.Release.SetResult();
        var resultB = await publishB.WaitAsync(GateTimeout, Ct);

        resultB.IsSuccess.Should().BeFalse();
        resultB.Failure!.Code.Should().Be("concurrency_conflict");
        (await CourseStateAsync(fixture, first)).Should().Be(VersionState.Published);
        (await CourseStateAsync(fixture, second)).Should().Be(VersionState.Approved);
        (await CourseLogsAsync(fixture, second)).Should().BeEmpty();
        (await OutboxAsync<CoursePublished>(fixture)).Select(e => e.CourseVersionId).Should().Equal(first);
    }

    [Fact]
    public async Task A_publication_whose_predecessor_was_withdrawn_in_the_meantime_is_409_and_changes_nothing()
    {
        var content = await PublishedContentAsync(_operator, "lekcja");
        var (courseId, first, rowFirst) = await CreateCourseDraftAsync(_author);
        await SaveCourseOkAsync(_author, first, rowFirst, Publishable(Module("M", content)));
        await CourseThroughAsync(_operator, first);
        var second = await InsertCourseVersionAsync(fixture, courseId, "pl", 2, VersionState.Approved, content);
        var gate = new PauseBeforeFirstUpdate();
        await using var write = CatalogWriteSide.Create(fixture, gate);
        var service = write.Workflow;

        var publishB = Task.Run(() => service.TransitionCourseAsync(second, VersionState.Published, null, "redaktor-b", "editor", Ct), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        await CourseTransitionOkAsync(_editor, first, "withdrawn");

        gate.Release.SetResult();
        var resultB = await publishB.WaitAsync(GateTimeout, Ct);

        resultB.Failure!.Code.Should().Be("concurrency_conflict");
        (await CourseStateAsync(fixture, first)).Should().Be(VersionState.Withdrawn);
        (await CourseStateAsync(fixture, second)).Should().Be(VersionState.Approved);
        (await CourseLogsAsync(fixture, first)).Select(l => l.Comment).Should().NotContain("superseded");
        (await OutboxAsync<CourseWithdrawn>(fixture)).Should().ContainSingle();
        (await OutboxAsync<CoursePublished>(fixture)).Should().ContainSingle();
    }

    [Fact]
    public async Task A_course_publication_claims_the_row_version_it_built_its_guards_and_event_from()
    {
        var content = await PublishedContentAsync(_operator, "lekcja");
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_author);
        await SaveCourseOkAsync(_author, versionId, rowVersion, Publishable(Module("M", content)));
        await CourseThroughAsync(_operator, versionId, "approved");
        var gate = new PauseBeforeFirstUpdate();
        await using var write = CatalogWriteSide.Create(fixture, gate);
        var service = write.Workflow;

        var publish = Task.Run(() => service.TransitionCourseAsync(versionId, VersionState.Published, null, "redaktor-b", "editor", Ct), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        // Wersja zmienia się bez zmiany stanu (np. ręczna poprawka w bazie): migawka zdarzenia jest już nieaktualna.
        await fixture.WithCatalogAsync(c => c.CourseVersions.Where(v => v.Id == versionId).ExecuteUpdateAsync(s => s.SetProperty(v => v.Title, "Zmieniony"), Ct));

        gate.Release.SetResult();
        var result = await publish.WaitAsync(GateTimeout, Ct);

        result.Failure!.Code.Should().Be("concurrency_conflict");
        (await CourseStateAsync(fixture, versionId)).Should().Be(VersionState.Approved);
        (await CourseLogsAsync(fixture, versionId)).Should().HaveCount(2);
        (await OutboxAsync<CoursePublished>(fixture)).Should().BeEmpty();
    }

    [Fact]
    public async Task A_course_save_cannot_slip_past_a_concurrent_course_delete()
    {
        var (courseId, versionId, rowVersion) = await CreateCourseDraftAsync(_author);
        var before = await LoadCourseVersionAsync(fixture, versionId);
        var gate = new PauseBeforeFirstUpdate();
        await using var write = CatalogWriteSide.Create(fixture, gate);
        var service = write.CourseVersions;

        var save = Task.Run(() => service.SaveAsync(versionId, Convert.FromBase64String(rowVersion), CommandFor("a"), "a", Ct), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        (await _operator.DeleteAsync($"/admin/courses/{courseId}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        gate.Release.SetResult();
        var result = await save.WaitAsync(GateTimeout, Ct);

        result.Failure!.Code.Should().Be("not_found");
        var after = await LoadCourseVersionAsync(fixture, versionId);
        (after.Title, Convert.ToBase64String(after.RowVersion)).Should().Be((before.Title, Convert.ToBase64String(before.RowVersion)));
        after.Tags.Should().BeEmpty();
    }

    [Fact]
    public async Task Creating_a_course_version_cannot_slip_past_a_concurrent_course_delete()
    {
        var courseId = await CreateCourseAsync(_author);
        var gate = new PauseBeforeFirstUpdate();
        await using var write = CatalogWriteSide.Create(fixture, gate);
        var service = write.CourseVersions;

        var create = Task.Run(() => service.CreateAsync(courseId, "pl", null, "a", Ct), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        (await _operator.DeleteAsync($"/admin/courses/{courseId}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        gate.Release.SetResult();
        var result = await create.WaitAsync(GateTimeout, Ct);

        result.Failure!.Code.Should().Be("not_found");
        (await fixture.WithCatalogAsync(c => c.CourseVersions.CountAsync(v => v.CourseId == courseId, Ct))).Should().Be(0);
    }
}
