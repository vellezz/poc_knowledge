using System.Net;
using Materials.Contracts;
using Materials.Domain.Common;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.IntegrationTests.Catalog.AdminApi;
using static Materials.IntegrationTests.Catalog.CourseApi;
using static Materials.IntegrationTests.Catalog.RaceHarness;

namespace Materials.IntegrationTests.Catalog;

/// <summary>
/// Deterministyczne przeploty obiegu wersji kursu (bramka wstrzymuje jedno żądanie przed zapisem albo przed zatwierdzeniem,
/// drugie przechodzi w całości): te same niezmienniki co dla materiałów — jedna publikacja w linii, żadnej opublikowanej
/// wersji usuniętego kursu, jedno zdarzenie na faktyczną zmianę stanu, nigdy 5xx.
/// </summary>
[Collection("app")]
public class CourseWorkflowConcurrencyTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _operator.Dispose();
        return ValueTask.CompletedTask;
    }

    /// <summary>Kurs z wersją z jedną opublikowaną lekcją, doprowadzoną do <paramref name="target"/>.</summary>
    private async Task<(Guid CourseId, Guid VersionId, Guid Lesson)> CourseVersionAsync(string target)
    {
        var lesson = await PublishedContentAsync(_operator, "lekcja");
        var (courseId, versionId, rowVersion) = await CreateCourseDraftAsync(_operator);
        await SaveCourseOkAsync(_operator, versionId, rowVersion, Publishable(Module("Moduł", lesson)));
        if (target != "draft")
            await CourseThroughAsync(_operator, versionId, target);
        return (courseId, versionId, lesson);
    }

    private Task<List<Guid>> PublishedAsync(Guid courseId)
        => fixture.WithTestDbAsync(db => db.CourseVersions
            .Where(v => v.CourseId == courseId && v.State == VersionState.Published).Select(v => v.Id).ToListAsync(Ct));

    private Task<bool> IsDeletedAsync(Guid courseId)
        => fixture.WithTestDbAsync(db => db.Courses.IgnoreQueryFilters().Where(c => c.Id == courseId).Select(c => c.IsDeleted).SingleAsync(Ct));

    private Task<HttpResponseMessage> DeleteAsync(Guid courseId) => _operator.DeleteAsync($"{Routes.Editorial.Courses}/{courseId}", Ct);

    // --- wycofanie a równoległe usunięcie kursu ---

    [Fact]
    public async Task A_withdrawal_decided_before_a_committed_deletion_announces_the_withdrawal_once()
    {
        var (courseId, versionId, _) = await CourseVersionAsync("published");
        var gate = new PauseBeforeSave();
        await using var host = fixture.WithDbInterceptor(gate);
        using var other = fixture.CreateClient(TestIdentity.Admin("operator", "operator-b"), host);

        var withdraw = Task.Run(() => CourseTransitionAsync(other, versionId, "withdrawn"), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        (await DeleteAsync(courseId)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        gate.Release.SetResult();

        (await withdraw.WaitAsync(GateTimeout, Ct)).StatusCode.Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.Conflict);
        (await CourseStateAsync(fixture, versionId)).Should().Be(VersionState.Withdrawn);
        (await OutboxAsync<CourseWithdrawn>(fixture)).Select(e => e.CourseVersionId).Should().Equal(versionId);
        (await CourseLogsAsync(fixture, versionId)).Count(l => l.ToState == VersionState.Withdrawn).Should().Be(1);
    }

    [Fact]
    public async Task A_deletion_started_while_a_withdrawal_was_committing_announces_the_withdrawal_once()
    {
        var (courseId, versionId, _) = await CourseVersionAsync("published");
        var gate = new PauseBeforeCommit();
        await using var host = fixture.WithDbInterceptor(gate);
        using var other = fixture.CreateClient(TestIdentity.Admin("operator", "operator-b"), host);

        var withdraw = Task.Run(() => CourseTransitionAsync(other, versionId, "withdrawn"), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        var delete = DeleteAsync(courseId);
        gate.Release.SetResult();

        (await withdraw.WaitAsync(GateTimeout, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await delete.WaitAsync(GateTimeout, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await IsDeletedAsync(courseId)).Should().BeTrue();
        (await OutboxAsync<CourseWithdrawn>(fixture)).Select(e => e.CourseVersionId).Should().Equal(versionId);
        (await CourseLogsAsync(fixture, versionId)).Count(l => l.ToState == VersionState.Withdrawn).Should().Be(1);
    }

    // --- publikacja a równoległe usunięcie kursu ---

    [Fact]
    public async Task A_deletion_committed_while_a_publication_was_deciding_wins_and_nothing_is_published()
    {
        var (courseId, versionId, _) = await CourseVersionAsync("approved");
        var gate = new PauseBeforeSave();
        await using var host = fixture.WithDbInterceptor(gate);
        using var other = fixture.CreateClient(TestIdentity.Admin("operator", "operator-b"), host);

        var publish = Task.Run(() => CourseTransitionAsync(other, versionId, "published"), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        (await DeleteAsync(courseId)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        gate.Release.SetResult();

        await (await publish.WaitAsync(GateTimeout, Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        (await CourseStateAsync(fixture, versionId)).Should().Be(VersionState.Approved);
        (await OutboxAsync<CoursePublished>(fixture)).Should().BeEmpty();
    }

    [Fact]
    public async Task A_deletion_started_while_a_publication_was_committing_withdraws_the_new_publication()
    {
        var (courseId, versionId, _) = await CourseVersionAsync("approved");
        var gate = new PauseBeforeCommit();
        await using var host = fixture.WithDbInterceptor(gate);
        using var other = fixture.CreateClient(TestIdentity.Admin("operator", "operator-b"), host);

        var publish = Task.Run(() => CourseTransitionAsync(other, versionId, "published"), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        var delete = DeleteAsync(courseId);
        gate.Release.SetResult();

        (await publish.WaitAsync(GateTimeout, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await delete.WaitAsync(GateTimeout, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await CourseStateAsync(fixture, versionId)).Should().Be(VersionState.Withdrawn);
        (await OutboxAsync<CoursePublished>(fixture)).Select(e => e.CourseVersionId).Should().Equal(versionId);
        (await OutboxAsync<CourseWithdrawn>(fixture)).Select(e => e.CourseVersionId).Should().Equal(versionId);
    }

    // --- przegrana rozstrzygana na świeżym stanie ---

    [Fact]
    public async Task A_publication_that_lost_the_line_to_a_competing_publication_is_decided_again_and_supersedes_it()
    {
        var (courseId, first, lesson) = await CourseVersionAsync("approved");
        var second = await InsertCourseVersionAsync(fixture, courseId, "pl", 2, VersionState.Approved, lesson);
        var gate = new PauseBeforeSave();
        await using var host = fixture.WithDbInterceptor(gate);
        using var other = fixture.CreateClient(TestIdentity.Admin("operator", "operator-b"), host);

        var publishB = Task.Run(() => CourseTransitionAsync(other, second, "published"), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        (await CourseTransitionAsync(_operator, first, "published")).StatusCode.Should().Be(HttpStatusCode.OK);
        gate.Release.SetResult();

        (await publishB.WaitAsync(GateTimeout, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await PublishedAsync(courseId)).Should().Equal(second);
        var superseded = (await CourseLogsAsync(fixture, first)).Last();
        (superseded.ToState, superseded.Comment, superseded.UserId).Should().Be((VersionState.Withdrawn, "superseded", "operator-b"));
        (await OutboxAsync<CoursePublished>(fixture)).Select(e => e.CourseVersionId).Should().Equal(first, second);
        (await OutboxAsync<CourseWithdrawn>(fixture)).Should().BeEmpty();
    }

    [Fact]
    public async Task A_publication_whose_predecessor_was_withdrawn_in_the_meantime_publishes_without_superseding_it_again()
    {
        var (courseId, first, lesson) = await CourseVersionAsync("published");
        var second = await InsertCourseVersionAsync(fixture, courseId, "pl", 2, VersionState.Approved, lesson);
        var gate = new PauseBeforeSave();
        await using var host = fixture.WithDbInterceptor(gate);
        using var other = fixture.CreateClient(TestIdentity.Admin("operator", "operator-b"), host);

        var publishB = Task.Run(() => CourseTransitionAsync(other, second, "published"), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        (await CourseTransitionAsync(_operator, first, "withdrawn")).StatusCode.Should().Be(HttpStatusCode.OK);
        gate.Release.SetResult();

        (await publishB.WaitAsync(GateTimeout, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await PublishedAsync(courseId)).Should().Equal(second);
        (await CourseLogsAsync(fixture, first)).Where(l => l.ToState == VersionState.Withdrawn).Should().ContainSingle()
            .Which.Comment.Should().NotBe("superseded");
        (await OutboxAsync<CourseWithdrawn>(fixture)).Select(e => e.CourseVersionId).Should().Equal(first);
        (await OutboxAsync<CoursePublished>(fixture)).Select(e => e.CourseVersionId).Should().Equal(first, second);
    }

    [Fact]
    public async Task An_operation_decided_on_a_state_that_changed_before_its_save_is_refused_by_the_fresh_state()
    {
        var (_, versionId, _) = await CourseVersionAsync("draft");
        var gate = new PauseBeforeSave();
        await using var host = fixture.WithDbInterceptor(gate);
        using var other = fixture.CreateClient(TestIdentity.Admin("operator", "operator-b"), host);

        var submitB = Task.Run(() => CourseTransitionAsync(other, versionId, "in_review"), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        (await CourseTransitionAsync(_operator, versionId, "in_review")).StatusCode.Should().Be(HttpStatusCode.OK);
        gate.Release.SetResult();

        await (await submitB.WaitAsync(GateTimeout, Ct)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "invalid_transition");
        (await CourseLogsAsync(fixture, versionId)).Should().ContainSingle().Which.UserId.Should().Be("operator-1");
    }

    [Fact]
    public async Task A_save_decided_before_a_committed_deletion_is_404_and_never_5xx()
    {
        var (courseId, versionId, _) = await CourseVersionAsync("draft");
        var rowVersion = Convert.ToBase64String((await LoadCourseVersionAsync(fixture, versionId)).RowVersion);
        var gate = new PauseBeforeSave();
        await using var host = fixture.WithDbInterceptor(gate);
        using var other = fixture.CreateClient(TestIdentity.Admin("operator", "operator-b"), host);

        var save = Task.Run(() => SaveCourseAsync(other, versionId, rowVersion, CourseCommand("Nowy")), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        (await DeleteAsync(courseId)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        gate.Release.SetResult();

        await (await save.WaitAsync(GateTimeout, Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        (await LoadCourseVersionAsync(fixture, versionId)).Title.Should().NotBe("Nowy");
    }
}
