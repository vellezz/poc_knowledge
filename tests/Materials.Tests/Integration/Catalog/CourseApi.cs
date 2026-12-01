using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Materials.Catalog.Application.Features.Courses;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Shared.Outbox;
using Materials.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.Tests.Integration.Catalog.AdminApi;

namespace Materials.Tests.Integration.Catalog;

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
            var response = await operatorClient.PostAsJsonAsync($"{Routes.Editorial.Versions}/{versionId}/transitions", new { to }, Ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        }

        return versionId;
    }

    // --- odczyt bazy ---

    public static Task<CourseVersion> LoadCourseVersionAsync(MaterialsAppFixture fixture, Guid versionId)
        => fixture.WithCatalogAsync(db => db.CourseVersions.AsNoTracking()
            .Include(v => v.Experiences).Include(v => v.Tags)
            .Include(v => v.Modules).ThenInclude(m => m.Lessons)
            .AsSplitQuery()
            .SingleAsync(v => v.Id == versionId, Ct));

    public static Task<VersionState> CourseStateAsync(MaterialsAppFixture fixture, Guid versionId)
        => fixture.WithCatalogAsync(db => db.CourseVersions.Where(v => v.Id == versionId).Select(v => v.State).SingleAsync(Ct));

    public static Task SetCourseStateAsync(MaterialsAppFixture fixture, Guid versionId, VersionState state, bool isMajorChange = false)
        => fixture.WithCatalogAsync(db => db.CourseVersions.Where(v => v.Id == versionId)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.State, state).SetProperty(v => v.IsMajorChange, isMajorChange), Ct));

    /// <summary>Wiersze dziennika kursu bez wpisu utworzenia, od najstarszego.</summary>
    public static Task<List<WorkflowLog>> CourseLogsAsync(MaterialsAppFixture fixture, Guid versionId)
        => fixture.WithCatalogAsync(db => db.WorkflowLogs.AsNoTracking()
            .Where(l => l.VersionId == versionId && l.FromState != null).OrderBy(l => l.At).ThenBy(l => l.Id).ToListAsync(Ct));

    public static async Task<List<T>> OutboxAsync<T>(MaterialsAppFixture fixture) where T : class
    {
        var rows = await fixture.WithCatalogAsync(db => db.Set<OutboxMessage>().AsNoTracking()
            .Where(m => m.Type == typeof(T).Name).OrderBy(m => m.CreatedAt).ToListAsync(Ct));
        return [.. rows.Select(r => JsonSerializer.Deserialize<T>(r.Payload, JsonSerializerOptions.Web)!)];
    }

    /// <summary>Kurs z wersją wprost w bazie, w danym stanie (do układów, których API nie pozwala zbudować).</summary>
    public static Task<Guid> InsertCourseVersionAsync(
        MaterialsAppFixture fixture, Guid courseId, string language, int versionNo, VersionState state, params Guid[] lessonContentIds)
        => fixture.WithCatalogAsync(async db =>
        {
            var version = new CourseVersion
            {
                Id = Guid.CreateVersion7(), CourseId = courseId, Language = language, VersionNo = versionNo, State = state,
                Title = $"Wersja {versionNo}", PublishedAt = state == VersionState.Published ? DateTimeOffset.UtcNow : null,
            };
            version.Experiences.Add(new CourseVersionExperience { Id = Guid.CreateVersion7(), ExperienceCode = "mental" });
            var module = new CourseModule { Id = Guid.CreateVersion7(), Order = 0, Title = "Moduł" };
            module.Lessons.AddRange(lessonContentIds.Select((id, i) => new Lesson { Id = Guid.CreateVersion7(), Order = i, ContentId = id }));
            version.Modules.Add(module);
            db.CourseVersions.Add(version);
            await db.SaveChangesAsync(Ct);
            return version.Id;
        });
}
