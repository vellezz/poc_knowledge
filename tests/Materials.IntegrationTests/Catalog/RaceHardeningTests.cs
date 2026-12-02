using System.Data.SqlTypes;
using System.Net;
using System.Net.Http.Json;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read.Models;
using Materials.Contracts;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.IntegrationTests.Catalog.AdminApi;
using static Materials.IntegrationTests.Catalog.CourseApi;

namespace Materials.IntegrationTests.Catalog;

/// <summary>
/// Wyścigi zapisu szkicu i nowej wersji z usunięciem rodzica (niezmienniki przy współbieżności optymistycznej: żadnej
/// odpowiedzi 5xx, nic nie przemyka się obok usunięcia) i kolejność dziennika obiegu.
/// </summary>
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
            (await VersionWorkflow.TransitionAsync(_operator, versionId, to)).StatusCode.Should().Be(HttpStatusCode.OK);
        return versionId;
    }

    [Fact]
    public async Task A_publication_of_an_unchanged_version_still_succeeds()
    {
        var versionId = await ApprovedContentVersionAsync();

        var response = await VersionWorkflow.TransitionAsync(_operator, versionId, "published");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await OutboxAsync<ContentPublished>(fixture)).Should().ContainSingle();
    }

    [Fact]
    public async Task A_content_save_racing_a_delete_never_fails_with_5xx_and_never_resurrects_the_content()
    {
        for (var round = 0; round < 6; round++)
        {
            var (contentId, versionId, rowVersion) = await CreateDraftAsync(_author, $"sen-{round}");

            var responses = await Task.WhenAll(
                SaveAsync(_author, versionId, rowVersion, Command("Nowa treść.")),
                _operator.DeleteAsync($"{Routes.Editorial.Contents}/{contentId}", Ct));

            responses.Should().OnlyContain(r => (int)r.StatusCode < 500);
            responses[1].StatusCode.Should().Be(HttpStatusCode.NoContent, "usunięcie przegrywa najwyżej raz i jest ponawiane");
            (await GetJsonAsync(_author, $"{Routes.Editorial.Contents}?limit=50")).GetProperty("items").EnumerateArray()
                .Should().NotContain(i => i.GetProperty("id").GetGuid() == contentId);
        }
    }

    [Fact]
    public async Task A_new_content_version_racing_a_delete_never_fails_with_5xx()
    {
        for (var round = 0; round < 6; round++)
        {
            var contentId = await CreateContentAsync(_author, $"sen-{round}");

            var responses = await Task.WhenAll(
                _author.PostAsJsonAsync($"{Routes.Editorial.Contents}/{contentId}/versions", new { language = "pl" }, Ct),
                _operator.DeleteAsync($"{Routes.Editorial.Contents}/{contentId}", Ct));

            responses.Should().OnlyContain(r => (int)r.StatusCode < 500);
        }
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
        await fixture.WithTestDbAsync(async db =>
        {
            // Wstawiane od końca, żeby kolejność wstawienia nie pokrywała się z kolejnością identyfikatorów.
            foreach (var i in new[] { 2, 0, 1 })
            {
                db.WorkflowLogs.Add(new WorkflowLogRow { Id = contentIds[i], VersionId = contentVersion, SubjectKind = SubjectKind.Content, FromState = VersionState.Draft, ToState = VersionState.InReview, UserId = "u", At = at, Comment = comments[i] });
                db.WorkflowLogs.Add(new WorkflowLogRow { Id = courseIds[i], VersionId = courseVersion, SubjectKind = SubjectKind.Course, FromState = VersionState.Draft, ToState = VersionState.InReview, UserId = "u", At = at, Comment = comments[i] });
                await db.SaveChangesAsync(Ct);
            }
        });

        foreach (var url in new[] { $"{Routes.Editorial.Versions}/{contentVersion}/workflow-log", $"{Routes.Editorial.CourseVersions}/{courseVersion}/workflow-log" })
        {
            var items = (await GetJsonAsync(_author, url)).GetProperty("items").EnumerateArray().ToList();
            items.Skip(1).Select(i => i.GetProperty("comment").GetString()).Should().Equal(comments, url);
        }
    }
}
