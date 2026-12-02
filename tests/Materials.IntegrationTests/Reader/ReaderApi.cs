using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Materials.Application.Features.ContentVersions.SaveVersion;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read;
using Materials.Infrastructure.Persistence.Read.Models;
using Materials.IntegrationTests.Infrastructure;
using static Materials.IntegrationTests.Catalog.AdminApi;

namespace Materials.IntegrationTests.Reader;

/// <summary>
/// Przygotowanie danych dla testów API czytelnika: publikacja, wycofanie i usunięcie przez API panelu
/// (klient operatora) oraz szybkie wstawianie wielu opublikowanych materiałów wprost w bazie.
/// </summary>
internal static class ReaderApi
{
    public static HttpClient Reader(this MaterialsAppFixture fixture, string experience = "mental", string language = "pl")
        => fixture.CreateClient(TestIdentity.Reader("czytelnik-1", experience, language));

    /// <summary>Komenda, którą da się opublikować: experience (domyślnie <c>mental</c>) i próg czytania ustawione.</summary>
    public static SaveVersionCommand Publishable(string title, string body = "Treść.", params string[] experiences)
        => Command(body, title) with { Experiences = experiences.Length == 0 ? ["mental"] : experiences, CompletionPercent = 100 };

    public static async Task<(Guid ContentId, Guid VersionId)> PublishAsync(
        HttpClient op, string slug, SaveVersionCommand? command = null, string language = "pl", string type = "article")
    {
        var contentId = await CreateContentAsync(op, slug, type);
        var versionId = await PublishVersionAsync(op, contentId, command ?? Publishable(slug), language);
        return (contentId, versionId);
    }

    /// <summary>Nowa wersja materiału przeprowadzona przez obieg aż do publikacji.</summary>
    public static async Task<Guid> PublishVersionAsync(HttpClient op, Guid contentId, SaveVersionCommand command, string language = "pl")
    {
        var versionId = await DraftVersionAsync(op, contentId, command, language);
        foreach (var to in new[] { "in_review", "approved", "published" })
            await TransitionOkAsync(op, versionId, to);
        return versionId;
    }

    /// <summary>Zapisany szkic nowej wersji materiału.</summary>
    public static async Task<Guid> DraftVersionAsync(HttpClient op, Guid contentId, SaveVersionCommand command, string language = "pl")
    {
        var (versionId, rowVersion) = await CreateVersionAsync(op, contentId, language);
        await SaveOkAsync(op, versionId, rowVersion, command);
        return versionId;
    }

    public static async Task TransitionOkAsync(HttpClient op, Guid versionId, string to)
    {
        var response = await VersionWorkflow.TransitionAsync(op, versionId, to);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
    }

    public static Task WithdrawAsync(HttpClient op, Guid versionId) => TransitionOkAsync(op, versionId, "withdrawn");

    public static async Task DeleteContentAsync(HttpClient op, Guid contentId)
    {
        var response = await op.DeleteAsync($"{Routes.Editorial.Contents}/{contentId}", Ct);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync(Ct));
    }

    public static async Task PutTagAsync(HttpClient op, string code, string language, string name)
    {
        var response = await op.PutAsJsonAsync($"{Routes.Editorial.Tags}/{code}/{language}", new { name }, Ct);
        response.IsSuccessStatusCode.Should().BeTrue(await response.Content.ReadAsStringAsync(Ct));
    }

    public static async Task PutTermAsync(HttpClient op, string code, string language, string name, string definition)
    {
        var response = await op.PutAsJsonAsync($"{Routes.Editorial.Terms}/{code}/{language}", new { name, definition }, Ct);
        response.IsSuccessStatusCode.Should().BeTrue(await response.Content.ReadAsStringAsync(Ct));
    }

    public static async Task PutPersonAsync(HttpClient op, string code, string language, string name, string? title = null, string? bio = null, string? photoMediaCode = null)
    {
        var response = await op.PutAsJsonAsync($"{Routes.Editorial.Persons}/{code}/{language}", new { name, title, bio, photoMediaCode }, Ct);
        response.IsSuccessStatusCode.Should().BeTrue(await response.Content.ReadAsStringAsync(Ct));
    }

    public static async Task<JsonElement> ReadOkAsync(this HttpClient client, string url)
    {
        var response = await client.GetAsync(url, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, text);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/json");
        return JsonDocument.Parse(text).RootElement;
    }

    public static async Task<JsonElement> BatchOkAsync(this HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync(Routes.Catalog.ContentsBatch, body, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, text);
        return JsonDocument.Parse(text).RootElement;
    }

    public static List<JsonElement> Items(this JsonElement page) => [.. page.GetProperty("items").EnumerateArray()];

    public static List<string> Slugs(this IEnumerable<JsonElement> summaries) => [.. summaries.Select(s => s.GetProperty("slug").GetString()!)];

    public static List<Guid> Ids(this IEnumerable<JsonElement> summaries) => [.. summaries.Select(s => s.GetProperty("id").GetGuid())];

    public static string? NextCursor(this JsonElement page)
        => page.TryGetProperty("nextCursor", out var next) && next.ValueKind == JsonValueKind.String ? next.GetString() : null;

    /// <summary>Wszystkie strony listy (kursor po kursorze), z opcjonalną akcją między stronami.</summary>
    public static async Task<List<List<JsonElement>>> WalkAsync(this HttpClient client, string url, Func<int, Task>? betweenPages = null)
    {
        var pages = new List<List<JsonElement>>();
        string? cursor = null;
        do
        {
            var separator = url.Contains('?') ? '&' : '?';
            var page = await client.ReadOkAsync(cursor is null ? url : $"{url}{separator}cursor={Uri.EscapeDataString(cursor)}");
            pages.Add(page.Items());
            cursor = page.NextCursor();
            if (cursor is not null && betweenPages is not null)
                await betweenPages(pages.Count);
        }
        while (cursor is not null && pages.Count < 100);

        return pages;
    }

    /// <summary>
    /// Opublikowany materiał wprost w bazie (szybko, do list z wieloma pozycjami). Treść jest pustym dokumentem;
    /// tagi muszą istnieć w słowniku, żeby mieć nazwę.
    /// </summary>
    public static Task<Guid> InsertPublishedAsync(
        MaterialsAppFixture fixture, string slug, string title, DateTimeOffset publishedAt,
        string language = "pl", string experience = "mental", ContentType type = ContentType.Article,
        string? level = null, string? ageBand = null, params string[] tags)
        => fixture.WithTestDbAsync(async db =>
        {
            var content = InsertContent(db, slug, title, publishedAt, language, experience, type, level, ageBand, tags);
            await db.SaveChangesAsync(Ct);
            return content.Id;
        });

    /// <summary>
    /// Wiele opublikowanych materiałów jednym zapisem: <c>{prefix}-{i:000}</c>, publikowane co <paramref name="step"/>
    /// (domyślnie sekundę) wstecz od <paramref name="newest"/> (domyślnie minutę temu).
    /// </summary>
    public static Task<List<Guid>> InsertManyPublishedAsync(
        MaterialsAppFixture fixture, string prefix, int count, DateTimeOffset? newest = null, TimeSpan? step = null)
        => fixture.WithTestDbAsync(async db =>
        {
            var start = newest ?? DateTimeOffset.UtcNow.AddMinutes(-1);
            var interval = step ?? TimeSpan.FromSeconds(1);
            var ids = new List<Guid>();
            for (var i = 0; i < count; i++)
                ids.Add(InsertContent(db, $"{prefix}-{i:000}", $"{prefix} {i:000}", start - (interval * i), "pl", "mental", ContentType.Article, null, null, []).Id);
            await db.SaveChangesAsync(Ct);
            return ids;
        });

    private static ContentRow InsertContent(
        TestDbContext db, string slug, string title, DateTimeOffset publishedAt,
        string language, string experience, ContentType type, string? level, string? ageBand, string[] tags)
    {
        var content = new ContentRow
        {
            Id = Guid.CreateVersion7(), Slug = slug, Type = type, CreatedAt = publishedAt, UpdatedAt = publishedAt,
        };
        var version = new ContentVersionRow
        {
            Id = Guid.CreateVersion7(), ContentId = content.Id, Language = Lang(language), VersionNo = 1, State = VersionState.Published,
            Title = title, Level = level, AgeBand = ageBand, PublishedAt = publishedAt, CompletionPercent = 100,
            BodyMarkdown = string.Empty, BodyJson = """{"schemaVersion":1,"blocks":[]}""", BodyText = string.Empty,
            BodyFormatVersion = 1, BodySchemaVersion = 1,
        };
        db.Contents.Add(content);
        db.ContentVersions.Add(version);
        db.ContentVersionExperiences.Add(new ContentVersionExperienceRow { Id = Guid.CreateVersion7(), VersionId = version.Id, ExperienceCode = Exp(experience) });
        db.ContentVersionTags.AddRange(tags.Select(t => new ContentVersionTagRow { Id = Guid.CreateVersion7(), VersionId = version.Id, TagCode = t }));
        return content;
    }
}
