using System.Data.SqlTypes;
using System.Net;
using System.Net.Http.Json;
using Materials.Catalog.Entities;
using Materials.Catalog.Versions;
using Materials.Catalog.Workflow;
using Materials.Contracts;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.IntegrationTests.Catalog.AdminApi;
using static Materials.IntegrationTests.Catalog.CourseApi;
using static Materials.IntegrationTests.Catalog.RaceHarness;

namespace Materials.IntegrationTests.Catalog;

/// <summary>Poprawki po przeglądzie Task 6: wiersz wersji w zajęciu publikacji, wyścigi z usunięciem rodzica, kolejność dziennika.</summary>
[Collection("app")]
public class RaceHardeningTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _author = fixture.CreateClient(TestIdentity.Admin("author", "autor-1"));
    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _author.Dispose();
        _operator.Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task<Guid> ApprovedContentVersionAsync(string slug = "sen")
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author, slug);
        await SaveOkAsync(_author, versionId, rowVersion, Command("Treść.") with { Experiences = ["mental"], CompletionPercent = 100 });
        foreach (var to in new[] { "in_review", "approved" })
            (await _operator.PostAsJsonAsync($"/admin/versions/{versionId}/transitions", new { to }, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        return versionId;
    }

    [Fact]
    public async Task A_content_publication_claims_the_row_version_it_built_its_guards_and_event_from()
    {
        var versionId = await ApprovedContentVersionAsync();
        var gate = new PauseBeforeFirstUpdate();
        await using var db = NewDb(fixture, gate);
        var service = new WorkflowService(db, TimeProvider.System);

        var publish = Task.Run(() => service.TransitionAsync(versionId, VersionState.Published, null, "redaktor-b", "editor", Ct), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        await fixture.WithCatalogAsync(c => c.ContentVersions.Where(v => v.Id == versionId).ExecuteUpdateAsync(s => s.SetProperty(v => v.Title, "Zmieniony"), Ct));

        gate.Release.SetResult();
        var result = await publish.WaitAsync(GateTimeout, Ct);

        result.Failure!.Code.Should().Be("concurrency_conflict");
        (await LoadVersionAsync(fixture, versionId)).State.Should().Be(VersionState.Approved);
        (await fixture.WithCatalogAsync(c => c.WorkflowLogs.CountAsync(l => l.VersionId == versionId && l.ToState == VersionState.Published, Ct))).Should().Be(0);
        (await OutboxAsync<ContentPublished>(fixture)).Should().BeEmpty();
    }

    [Fact]
    public async Task A_publication_of_an_unchanged_version_still_succeeds()
    {
        var versionId = await ApprovedContentVersionAsync();

        var response = await _operator.PostAsJsonAsync($"/admin/versions/{versionId}/transitions", new { to = "published" }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await OutboxAsync<ContentPublished>(fixture)).Should().ContainSingle();
    }

    [Fact]
    public async Task A_content_save_cannot_slip_past_a_concurrent_content_delete()
    {
        var (contentId, versionId, rowVersion) = await CreateDraftAsync(_author);
        var before = await LoadVersionAsync(fixture, versionId);
        var gate = new PauseBeforeFirstUpdate();
        await using var db = NewDb(fixture, gate);
        var service = new ContentVersionService(db, TimeProvider.System);

        var save = Task.Run(() => service.SaveAsync(versionId, Convert.FromBase64String(rowVersion), Command("Nowa treść.", "Nowy"), "a", Ct), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        (await _operator.DeleteAsync($"/admin/contents/{contentId}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        gate.Release.SetResult();
        var result = await save.WaitAsync(GateTimeout, Ct);

        result.Failure!.Code.Should().Be("not_found");
        var after = await LoadVersionAsync(fixture, versionId);
        (after.Title, after.BodyMarkdown, Convert.ToBase64String(after.RowVersion))
            .Should().Be((before.Title, before.BodyMarkdown, Convert.ToBase64String(before.RowVersion)));
    }

    [Fact]
    public async Task Creating_a_content_version_cannot_slip_past_a_concurrent_content_delete()
    {
        var contentId = await CreateContentAsync(_author, "sen");
        var gate = new PauseBeforeFirstUpdate();
        await using var db = NewDb(fixture, gate);
        var service = new ContentVersionService(db, TimeProvider.System);

        var create = Task.Run(() => service.CreateAsync(contentId, "pl", null, "a", Ct), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        (await _operator.DeleteAsync($"/admin/contents/{contentId}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        gate.Release.SetResult();
        var result = await create.WaitAsync(GateTimeout, Ct);

        result.Failure!.Code.Should().Be("not_found");
        (await fixture.WithCatalogAsync(c => c.ContentVersions.CountAsync(v => v.ContentId == contentId, Ct))).Should().Be(0);
    }

    [Fact]
    public async Task Workflow_logs_with_equal_timestamps_are_ordered_by_id_for_contents_and_courses()
    {
        var (_, contentVersion, _) = await CreateDraftAsync(_author);
        var (_, courseVersion, _) = await CreateCourseDraftAsync(_author);
        var at = DateTimeOffset.UtcNow.AddMinutes(1);
        // Kolejność identyfikatorów w SQL Servera (uniqueidentifier porównuje bajty od końca) — taką ma mieć odpowiedź.
        var contentIds = Enumerable.Range(0, 3).Select(_ => Guid.NewGuid()).OrderBy(g => new SqlGuid(g)).ToArray();
        var courseIds = Enumerable.Range(0, 3).Select(_ => Guid.NewGuid()).OrderBy(g => new SqlGuid(g)).ToArray();
        string[] comments = ["pierwszy", "drugi", "trzeci"];
        await fixture.WithCatalogAsync(async db =>
        {
            // Wstawiane od końca, żeby kolejność wstawienia nie pokrywała się z kolejnością identyfikatorów.
            foreach (var i in new[] { 2, 0, 1 })
            {
                db.WorkflowLogs.Add(new WorkflowLog { Id = contentIds[i], VersionId = contentVersion, SubjectKind = SubjectKind.Content, FromState = VersionState.Draft, ToState = VersionState.InReview, UserId = "u", At = at, Comment = comments[i] });
                db.WorkflowLogs.Add(new WorkflowLog { Id = courseIds[i], VersionId = courseVersion, SubjectKind = SubjectKind.Course, FromState = VersionState.Draft, ToState = VersionState.InReview, UserId = "u", At = at, Comment = comments[i] });
                await db.SaveChangesAsync(Ct);
            }
        });

        foreach (var url in new[] { $"/admin/versions/{contentVersion}/workflow-log", $"/admin/course-versions/{courseVersion}/workflow-log" })
        {
            var items = (await GetJsonAsync(_author, url)).GetProperty("items").EnumerateArray().ToList();
            items.Skip(1).Select(i => i.GetProperty("comment").GetString()).Should().Equal(comments, url);
        }
    }
}
