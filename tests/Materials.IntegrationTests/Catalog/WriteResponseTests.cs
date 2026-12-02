using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Materials.IntegrationTests.Infrastructure;
using static Materials.IntegrationTests.Catalog.AdminApi;
using static Materials.IntegrationTests.Catalog.CourseApi;
using static Materials.IntegrationTests.Catalog.RaceHarness;
using Actions = Materials.IntegrationTests.Infrastructure.Routes.Editorial.VersionActions;

namespace Materials.IntegrationTests.Catalog;

/// <summary>
/// Odpowiedź zapisu opisuje TEN zapis: ETag i treść pochodzą z agregatu zapisanego w żądaniu, nie z ponownego odczytu bazy.
/// Drugi piszący, który zdąży zatwierdzić swoją zmianę (albo usunąć materiał) między zatwierdzeniem a odpowiedzią, nie zmienia
/// odpowiedzi pierwszego, a zatwierdzony zapis nigdy nie odpowiada 404.
/// </summary>
[Collection("app")]
public class WriteResponseTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _operator.Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task<string> CurrentRowVersionAsync(Guid versionId)
        => Convert.ToBase64String((await LoadVersionAsync(fixture, versionId)).RowVersion);

    [Fact]
    public async Task A_save_answers_with_its_own_row_version_and_body_although_a_second_writer_committed_and_deleted_before_the_response()
    {
        var (contentId, versionId, rowVersion) = await CreateDraftAsync(_operator, "sen");
        var gate = new PauseAfterCommit();
        await using var host = fixture.WithDbInterceptor(gate);
        using var first = fixture.CreateClient(TestIdentity.Admin("operator", "operator-a"), host);

        var save = Task.Run(() => SaveAsync(first, versionId, rowVersion, Command("Treść A.", "Tytuł A")), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        var written = await CurrentRowVersionAsync(versionId);
        var second = await SaveOkAsync(_operator, versionId, written, Command("Treść B.", "Tytuł B"));
        (await _operator.DeleteAsync($"{Routes.Editorial.Contents}/{contentId}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        gate.Release.SetResult();

        var response = await save.WaitAsync(GateTimeout, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        body.GetProperty("rowVersion").GetString().Should().Be(written).And.NotBe(second);
        response.Headers.ETag!.Tag.Should().Contain(written);
        body.GetProperty("bodyMarkdown").GetString().Should().Be("Treść A.");
    }

    [Fact]
    public async Task A_workflow_transition_answers_with_its_own_row_version_although_a_second_writer_committed_before_the_response()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_operator, "sen");
        await SaveOkAsync(_operator, versionId, rowVersion, Command("Treść.") with { Experiences = ["mental"], CompletionPercent = 100 });
        var gate = new PauseAfterCommit();
        await using var host = fixture.WithDbInterceptor(gate);
        using var first = fixture.CreateClient(TestIdentity.Admin("operator", "operator-a"), host);

        var submit = Task.Run(() => VersionWorkflow.PostAsync(first, versionId, Actions.Submit), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        var written = await CurrentRowVersionAsync(versionId);
        (await VersionWorkflow.PostAsync(_operator, versionId, Actions.Approve)).StatusCode.Should().Be(HttpStatusCode.OK);
        gate.Release.SetResult();

        var response = await submit.WaitAsync(GateTimeout, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        (body.GetProperty("state").GetString(), body.GetProperty("rowVersion").GetString()).Should().Be(("in_review", written));
    }

    [Fact]
    public async Task A_course_save_answers_with_its_own_row_version_although_the_course_was_deleted_before_the_response()
    {
        var (courseId, versionId, rowVersion) = await CreateCourseDraftAsync(_operator);
        var gate = new PauseAfterCommit();
        await using var host = fixture.WithDbInterceptor(gate);
        using var first = fixture.CreateClient(TestIdentity.Admin("operator", "operator-a"), host);

        var save = Task.Run(() => SaveCourseAsync(first, versionId, rowVersion, CourseCommand("Kurs A")), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        var written = Convert.ToBase64String((await LoadCourseVersionAsync(fixture, versionId)).RowVersion);
        (await _operator.DeleteAsync($"{Routes.Editorial.Courses}/{courseId}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        gate.Release.SetResult();

        var response = await save.WaitAsync(GateTimeout, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("rowVersion").GetString().Should().Be(written);
    }
}
