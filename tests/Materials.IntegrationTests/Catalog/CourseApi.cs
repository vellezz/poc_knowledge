using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Materials.Application.Features.CourseVersions.SaveCourseVersion;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read.Models;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.IntegrationTests.Catalog.AdminApi;

namespace Materials.IntegrationTests.Catalog;

/// <summary>Wywołania API kursów i przygotowanie danych (kursy, lekcje, opublikowane materiały) wspólne dla testów kursów.</summary>
internal static class CourseApi
{
    public static CourseModuleItem Module(string title, params Guid[] lessons) => new(title, lessons);

    public static SaveCourseVersionCommand CourseCommand(string title = "Kurs", params CourseModuleItem[] modules) => new(
        Title: title, Summary: null, DurationSec: null, Level: null, AgeBand: null,
        ReviewDueAt: null, IsMajorChange: false, Experiences: [], Tags: [], Modules: modules);

    /// <summary>Komenda, którą da się opublikować (experience ustawione), o ile moduły mają lekcje.</summary>
    public static SaveCourseVersionCommand Publishable(params CourseModuleItem[] modules)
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

    public static Task<HttpResponseMessage> SaveCourseAsync(HttpClient client, Guid versionId, string? rowVersion, SaveCourseVersionCommand command)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, $"{Routes.Editorial.CourseVersions}/{versionId}")
        {
            Content = JsonContent.Create(command, options: JsonSerializerOptions.Web),
        };
        if (rowVersion is not null)
            request.Headers.TryAddWithoutValidation("If-Match", rowVersion);
        return client.SendAsync(request, Ct);
    }

    public static async Task<string> SaveCourseOkAsync(HttpClient client, Guid versionId, string rowVersion, SaveCourseVersionCommand command)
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

    /// <summary>Przepuszcza szkic przez obieg aż do stanu <paramref name="target"/> (jednym klientem o roli operatora).</summary>
    public static async Task CourseThroughAsync(HttpClient operatorClient, Guid versionId, string target = "published")
    {
        foreach (var to in new[] { "in_review", "approved", "published" })
        {
            await CourseTransitionOkAsync(operatorClient, versionId, to);
            if (to == target)
                return;
        }
    }

    // --- materiały jako lekcje ---

    /// <summary>Materiał z opublikowaną wersją w danym języku (jeden klient o roli operatora).</summary>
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

    // --- odczyt bazy ---

    public static Task<StoredCourseVersion> LoadCourseVersionAsync(MaterialsAppFixture fixture, Guid versionId)
        => fixture.WithTestDbAsync(db => db.CourseVersions.AsNoTracking()
            .Where(v => v.Id == versionId)
            .Select(v => new StoredCourseVersion(
                v,
                db.CourseVersionExperiences.Where(x => x.VersionId == v.Id).ToList(),
                db.CourseVersionTags.Where(x => x.VersionId == v.Id).ToList(),
                db.CourseModules.Where(m => m.CourseVersionId == v.Id)
                    .Select(m => new StoredCourseModule(m, db.Lessons.Where(l => l.CourseModuleId == m.Id).ToList()))
                    .ToList()))
            .AsSplitQuery()
            .SingleAsync(Ct));

    public static Task<VersionState> CourseStateAsync(MaterialsAppFixture fixture, Guid versionId)
        => fixture.WithTestDbAsync(db => db.CourseVersions.Where(v => v.Id == versionId).Select(v => v.State).SingleAsync(Ct));

    public static Task SetCourseStateAsync(MaterialsAppFixture fixture, Guid versionId, VersionState state, bool isMajorChange = false)
        => fixture.WithTestDbAsync(db => db.CourseVersions.Where(v => v.Id == versionId)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.State, state).SetProperty(v => v.IsMajorChange, isMajorChange), Ct));

    /// <summary>Wiersze dziennika kursu bez wpisu utworzenia, od najstarszego.</summary>
    public static Task<List<WorkflowLogRow>> CourseLogsAsync(MaterialsAppFixture fixture, Guid versionId)
        => fixture.WithTestDbAsync(db => db.WorkflowLogs.AsNoTracking()
            .Where(l => l.VersionId == versionId && l.FromState != null).OrderBy(l => l.At).ThenBy(l => l.Id).ToListAsync(Ct));

    public static Task<List<T>> OutboxAsync<T>(MaterialsAppFixture fixture) where T : class => fixture.OutboxAsync<T>();

    /// <summary>Kurs z wersją wprost w bazie, w danym stanie (do układów, których API nie pozwala zbudować).</summary>
    public static Task<Guid> InsertCourseVersionAsync(
        MaterialsAppFixture fixture, Guid courseId, string language, int versionNo, VersionState state, params Guid[] lessonContentIds)
        => fixture.WithTestDbAsync(async db =>
        {
            var version = new CourseVersionRow
            {
                Id = Guid.CreateVersion7(), CourseId = courseId, Language = Lang(language), VersionNo = versionNo, State = state,
                Title = $"Wersja {versionNo}", PublishedAt = state == VersionState.Published ? DateTimeOffset.UtcNow : null,
            };
            var module = new CourseModuleRow { Id = Guid.CreateVersion7(), CourseVersionId = version.Id, Order = 0, Title = "Moduł" };
            db.CourseVersions.Add(version);
            db.CourseVersionExperiences.Add(new CourseVersionExperienceRow { Id = Guid.CreateVersion7(), VersionId = version.Id, ExperienceCode = Exp("mental") });
            db.CourseModules.Add(module);
            db.Lessons.AddRange(lessonContentIds.Select((id, i) => new LessonRow { Id = Guid.CreateVersion7(), CourseModuleId = module.Id, Order = i, ContentId = id }));
            await db.SaveChangesAsync(Ct);
            return version.Id;
        });
}
