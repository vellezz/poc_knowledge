using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Materials.Application.Features.CourseVersions.SaveCourseVersion;
using Materials.Domain.Common;
using Materials.Domain.CourseVersions;
using Materials.Domain.Workflow;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.IntegrationTests.Catalog.AdminApi;

namespace Materials.IntegrationTests.Catalog;

internal static class CourseApi
{
    public static CourseModuleItem Module(string title, params Guid[] lessons) => new(title, lessons);

    public static SaveCourseVersionInput CourseCommand(string title = "Kurs", params CourseModuleItem[] modules) => new(
        Title: title, Summary: null, DurationSec: null, Level: null, AgeBand: null,
        ReviewDueAt: null, IsMajorChange: false, Experiences: [], Tags: [], Modules: modules);

    public static SaveCourseVersionInput Publishable(params CourseModuleItem[] modules)
        => CourseCommand("Kurs", modules) with { Experiences = ["mental"] };

    public static async Task<Guid> CreateCourseAsync(HttpClient client, string slug = "kurs")
    {
        var response = await client.PostAsJsonAsync(Routes.Editorial.Courses, new { slug }, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
    }

    public static async Task<(Guid Id, string RowVersion)> CreateCourseVersionAsync(
        HttpClient client, Guid courseId, string language = "pl", Guid? fromVersionId = null)
    {
        var response = await client.PostAsJsonAsync($"{Routes.Editorial.Courses}/{courseId}/versions", new { language, fromVersionId }, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        return (json.GetProperty("id").GetGuid(), json.GetProperty("rowVersion").GetString()!);
    }

    public static async Task<(Guid CourseId, Guid VersionId, string RowVersion)> CreateCourseDraftAsync(
        HttpClient client, string slug = "kurs", string language = "pl")
    {
        var courseId = await CreateCourseAsync(client, slug);
        var (versionId, rowVersion) = await CreateCourseVersionAsync(client, courseId, language);
        return (courseId, versionId, rowVersion);
    }

    public static Task<HttpResponseMessage> SaveCourseAsync(HttpClient client, Guid versionId, string? rowVersion, SaveCourseVersionInput command)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, $"{Routes.Editorial.CourseVersions}/{versionId}")
        {
            Content = JsonContent.Create(command, options: JsonSerializerOptions.Web),
        };
        if (rowVersion is not null)
            request.Headers.TryAddWithoutValidation("If-Match", rowVersion);
        return client.SendAsync(request, Ct);
    }

    public static async Task<string> SaveCourseOkAsync(HttpClient client, Guid versionId, string rowVersion, SaveCourseVersionInput command)
    {
        var response = await SaveCourseAsync(client, versionId, rowVersion, command);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("rowVersion").GetString()!;
    }

    public static Task<HttpResponseMessage> CourseTransitionAsync(HttpClient client, Guid versionId, string to, string? comment = null)
        => client.PostAsJsonAsync($"{Routes.Editorial.CourseVersions}/{versionId}/transitions", new { to, comment }, Ct);

    public static async Task<JsonElement> CourseTransitionOkAsync(HttpClient client, Guid versionId, string to, string? comment = null)
    {
        var response = await CourseTransitionAsync(client, versionId, to, comment);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    public static async Task CourseThroughAsync(HttpClient operatorClient, Guid versionId, string target = "published")
    {
        foreach (var to in new[] { "in_review", "approved", "published" })
        {
            await CourseTransitionOkAsync(operatorClient, versionId, to);
            if (to == target)
                return;
        }
    }

    public static async Task<Guid> PublishedContentAsync(HttpClient operatorClient, string slug, string language = "pl")
    {
        var contentId = await CreateContentAsync(operatorClient, slug);
        await PublishContentVersionAsync(operatorClient, contentId, language);
        return contentId;
    }

    public static async Task<Guid> PublishContentVersionAsync(HttpClient operatorClient, Guid contentId, string language)
    {
        var (versionId, rowVersion) = await CreateVersionAsync(operatorClient, contentId, language);
        await SaveOkAsync(operatorClient, versionId, rowVersion, Command("Treść.", "Materiał") with { Experiences = ["mental"], CompletionPercent = 100 });
        foreach (var to in new[] { "in_review", "approved", "published" })
        {
            var response = await VersionWorkflow.TransitionAsync(operatorClient, versionId, to);
            response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        }

        return versionId;
    }

    public static async Task<StoredCourseVersion> LoadCourseVersionAsync(MaterialsAppFixture fixture, Guid versionId)
        => new(await fixture.WithTestDbAsync(db => db.CourseVersions.IgnoreQueryFilters().AsNoTracking()
            .Include(v => v.Experiences).Include(v => v.Tags).Include(v => v.Modules).ThenInclude(m => m.Lessons)
            .AsSplitQuery()
            .SingleAsync(v => v.Id == CourseVersionId.From(versionId), Ct)));

    public static Task<VersionState> CourseStateAsync(MaterialsAppFixture fixture, Guid versionId)
        => fixture.WithTestDbAsync(db => db.CourseVersions.IgnoreQueryFilters().Where(v => v.Id == CourseVersionId.From(versionId)).Select(v => v.State).SingleAsync(Ct));

    public static Task SetCourseStateAsync(MaterialsAppFixture fixture, Guid versionId, VersionState state, bool isMajorChange = false)
        => fixture.WithTestDbAsync(db => db.CourseVersions.Where(v => v.Id == CourseVersionId.From(versionId))
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.State, state).SetProperty(v => v.IsMajorChange, isMajorChange), Ct));

    public static Task<List<WorkflowLog>> CourseLogsAsync(MaterialsAppFixture fixture, Guid versionId)
        => fixture.WithTestDbAsync(db => db.WorkflowLogs.AsNoTracking()
            .Where(l => l.VersionId == versionId && l.FromState != null).OrderBy(l => l.At).ThenBy(l => l.Id).ToListAsync(Ct));

    public static Task<List<T>> OutboxAsync<T>(MaterialsAppFixture fixture) where T : class => fixture.OutboxAsync<T>();

    public static Task<Guid> InsertCourseVersionAsync(
        MaterialsAppFixture fixture, Guid courseId, string language, int versionNo, VersionState state, params Guid[] lessonContentIds)
        => fixture.WithTestDbAsync(async db =>
        {
            var version = db.Seed<CourseVersion>(new
            {
                CourseId = courseId, Language = language, VersionNo = versionNo, State = state,
                Title = $"Wersja {versionNo}", PublishedAt = state == VersionState.Published ? DateTimeOffset.UtcNow : (DateTimeOffset?)null,
            });
            db.Seed<CourseExperience>(new { VersionId = version.Id, Code = "mental" });
            var module = db.Seed<CourseModule>(new { VersionId = version.Id, Order = 0, Title = "Moduł" });
            foreach (var (id, i) in lessonContentIds.Select((id, i) => (id, i)))
                db.Seed<Lesson>(new { CourseModuleId = module.Id, Order = i, ContentId = id });
            await db.SaveChangesAsync(Ct);
            return version.Id.Value;
        });
}
