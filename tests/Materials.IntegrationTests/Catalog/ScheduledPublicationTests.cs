using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Materials.Application.Features.Publications.PublishDueVersions;
using Materials.Domain.ContentVersions;
using Materials.IntegrationTests.Infrastructure;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Materials.IntegrationTests.Catalog.AdminApi;

namespace Materials.IntegrationTests.Catalog;

[Collection("app")]
public class ScheduledPublicationTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));
    private readonly HttpClient _author = fixture.CreateClient(TestIdentity.Admin("author", "autor-7"));

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task An_approved_version_is_published_when_its_planned_time_comes_and_one_that_cannot_be_gets_a_remark()
    {
        var (_, ready, rowVersion) = await CreateDraftAsync(_operator, "gotowy");
        await SaveOkAsync(_operator, ready, rowVersion, Command("Treść.", "Gotowy") with { Experiences = ["mental"], CompletionPercent = 80 });
        var (_, bare, _) = await CreateDraftAsync(_operator, "bez-aplikacji"); // without an application it cannot be published
        var tomorrow = DateTimeOffset.UtcNow.AddDays(1);

        (await PlanAsync(_operator, ready, tomorrow)).StatusCode.Should().Be(HttpStatusCode.Conflict, "only an approved version is planned");
        foreach (var id in new[] { ready, bare })
        {
            (await VersionWorkflow.TransitionAsync(_operator, id, "in_review")).StatusCode.Should().Be(HttpStatusCode.OK);
            (await VersionWorkflow.TransitionAsync(_operator, id, "approved")).StatusCode.Should().Be(HttpStatusCode.OK);
        }
        (await PlanAsync(_operator, ready, DateTimeOffset.UtcNow.AddMinutes(-1))).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await PlanAsync(_operator, ready, null)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await PlanAsync(_author, ready, tomorrow)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await PlanAsync(_operator, ready, tomorrow)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await PlanAsync(_operator, bare, tomorrow)).StatusCode.Should().Be(HttpStatusCode.OK);

        var planned = await VersionAsync(ready);
        planned.GetProperty("publishAt").GetDateTimeOffset().Should().BeCloseTo(tomorrow, TimeSpan.FromSeconds(1));
        planned.GetProperty("publishBy").GetString().Should().Be("operator-1");
        var listed = (await GetJsonAsync(_operator, $"{Routes.Editorial.Contents}?q=Gotowy")).GetProperty("items")[0].GetProperty("versions")[0];
        listed.GetProperty("publishAt").ValueKind.Should().Be(JsonValueKind.String);
        (await PublishDueAsync()).Should().Be(new DuePublications(0, 0), "the time has not come yet");

        await fixture.WithTestDbAsync(db => db.ContentVersions.ExecuteUpdateAsync(s => s.SetProperty(v => v.PublishAt, DateTimeOffset.UtcNow.AddMinutes(-1)), Ct));
        (await PublishDueAsync()).Should().Be(new DuePublications(1, 1));
        (await PublishDueAsync()).Should().Be(new DuePublications(0, 0), "a plan that failed is not tried again");

        var published = await VersionAsync(ready);
        published.GetProperty("state").GetString().Should().Be("published");
        published.GetProperty("publishAt").ValueKind.Should().Be(JsonValueKind.Null);
        var last = await LastLogAsync(ready);
        (last.GetProperty("toState").GetString(), last.GetProperty("userId").GetString(), last.GetProperty("comment").GetString())
            .Should().Be(("published", "operator-1", "scheduled"));

        var left = await VersionAsync(bare);
        left.GetProperty("state").GetString().Should().Be("approved");
        left.GetProperty("publishAt").ValueKind.Should().Be(JsonValueKind.Null);
        (await LastLogAsync(bare)).GetProperty("comment").GetString().Should().StartWith("Zaplanowana publikacja nie udała się.");
    }

    [Fact]
    public async Task A_plan_is_called_off_by_hand_and_by_sending_the_version_back()
    {
        var (_, versionId, _) = await CreateDraftAsync(_operator);
        (await VersionWorkflow.TransitionAsync(_operator, versionId, "in_review")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await VersionWorkflow.TransitionAsync(_operator, versionId, "approved")).StatusCode.Should().Be(HttpStatusCode.OK);
        var tomorrow = DateTimeOffset.UtcNow.AddDays(1);

        (await PlanAsync(_operator, versionId, tomorrow)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await VersionWorkflow.PostAsync(_operator, versionId, "unschedule")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await VersionAsync(versionId)).GetProperty("publishAt").ValueKind.Should().Be(JsonValueKind.Null);

        (await PlanAsync(_operator, versionId, tomorrow)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await VersionWorkflow.TransitionAsync(_operator, versionId, "draft")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await VersionAsync(versionId)).GetProperty("publishAt").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task A_course_version_takes_remarks_and_a_plan_the_same_way_and_one_that_cannot_be_published_gets_a_remark()
    {
        var created = await _operator.PostAsJsonAsync(Routes.Editorial.Courses, new { }, Ct);
        created.StatusCode.Should().Be(HttpStatusCode.Created, await created.Content.ReadAsStringAsync(Ct));
        var courseId = (await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
        var added = await _operator.PostAsJsonAsync($"{Routes.Editorial.Courses}/{courseId}/versions", new { language = "pl" }, Ct);
        added.StatusCode.Should().Be(HttpStatusCode.Created, await added.Content.ReadAsStringAsync(Ct));
        var versionId = (await added.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
        var versions = Routes.Editorial.CourseVersions;

        (await VersionWorkflow.PostAsync(_operator, versions, versionId, Routes.Editorial.VersionActions.Comment, "Dodaj lekcje.")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await VersionWorkflow.TransitionAsync(_operator, versions, versionId, "in_review")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await VersionWorkflow.TransitionAsync(_operator, versions, versionId, "approved")).StatusCode.Should().Be(HttpStatusCode.OK);
        var plan = await _operator.PostAsJsonAsync($"{versions}/{versionId}/transitions", new { action = "schedule", publishAt = DateTimeOffset.UtcNow.AddDays(1) }, Ct);
        plan.StatusCode.Should().Be(HttpStatusCode.OK);
        (await GetJsonAsync(_operator, $"{versions}/{versionId}")).GetProperty("publishBy").GetString().Should().Be("operator-1");
        var listed = (await GetJsonAsync(_operator, Routes.Editorial.Courses)).GetProperty("items")[0].GetProperty("versions")[0];
        listed.GetProperty("publishAt").ValueKind.Should().Be(JsonValueKind.String);

        await fixture.WithTestDbAsync(db => db.CourseVersions.ExecuteUpdateAsync(s => s.SetProperty(v => v.PublishAt, DateTimeOffset.UtcNow.AddMinutes(-1)), Ct));
        (await PublishDueAsync()).Should().Be(new DuePublications(0, 1), "a course without an application cannot be published");

        var left = await GetJsonAsync(_operator, $"{versions}/{versionId}");
        (left.GetProperty("state").GetString(), left.GetProperty("publishAt").ValueKind).Should().Be(("approved", JsonValueKind.Null));
        var log = (await GetJsonAsync(_operator, $"{versions}/{versionId}/workflow-log")).GetProperty("items");
        log[1].GetProperty("comment").GetString().Should().Be("Dodaj lekcje.");
        log[log.GetArrayLength() - 1].GetProperty("comment").GetString().Should().StartWith("Zaplanowana publikacja nie udała się.");
    }

    private static Task<HttpResponseMessage> PlanAsync(HttpClient client, Guid versionId, DateTimeOffset? publishAt)
        => client.PostAsJsonAsync($"{Routes.Editorial.Versions}/{versionId}/transitions", new { action = "schedule", publishAt }, Ct);

    private Task<JsonElement> VersionAsync(Guid versionId) => GetJsonAsync(_operator, $"{Routes.Editorial.Versions}/{versionId}");

    private async Task<JsonElement> LastLogAsync(Guid versionId)
    {
        var log = (await GetJsonAsync(_operator, $"{Routes.Editorial.Versions}/{versionId}/workflow-log")).GetProperty("items");
        return log[log.GetArrayLength() - 1];
    }

    private async Task<DuePublications> PublishDueAsync()
    {
        await using var scope = fixture.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new PublishDueVersionsCommand(50), Ct);
        result.TryGetValue(out var done, out _).Should().BeTrue();
        return done!;
    }
}
