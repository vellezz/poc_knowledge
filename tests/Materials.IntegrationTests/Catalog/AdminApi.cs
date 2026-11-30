using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Materials.Catalog;
using Materials.Catalog.Entities;
using Materials.Catalog.Versions;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Materials.IntegrationTests.Catalog;

/// <summary>Wywołania API panelu i przygotowanie danych redakcyjnych wspólne dla testów katalogu.</summary>
internal static class AdminApi
{
    public static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static string SamplePath => Path.Combine(AppContext.BaseDirectory, "Samples", "sample.md");

    public static string Sample => File.ReadAllText(SamplePath);

    public static SaveVersionCommand Command(string body = "", string title = "Sen") => new(
        Title: title, Summary: null, DurationSec: null, Level: null, AgeBand: null,
        ReviewDueAt: null, IsMajorChange: false,
        CompletionPercent: null, CompletionMinSec: null,
        MinAppVersion: null, AllowOffline: false, OfflineSizeBytes: null,
        BodyMarkdown: body,
        Experiences: [], Tags: [], Persons: [], Sources: [], FollowUps: []);

    public static async Task<Guid> CreateContentAsync(HttpClient client, string slug, string type = "article")
    {
        var response = await client.PostAsJsonAsync("/admin/contents", new { slug, type }, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
    }

    public static async Task<(Guid Id, string RowVersion)> CreateVersionAsync(
        HttpClient client, Guid contentId, string language = "pl", Guid? fromVersionId = null)
    {
        var response = await client.PostAsJsonAsync($"/admin/contents/{contentId}/versions", new { language, fromVersionId }, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        return (json.GetProperty("id").GetGuid(), json.GetProperty("rowVersion").GetString()!);
    }

    /// <summary>Materiał z jednym szkicem w danym języku.</summary>
    public static async Task<(Guid ContentId, Guid VersionId, string RowVersion)> CreateDraftAsync(
        HttpClient client, string slug = "sen", string language = "pl")
    {
        var contentId = await CreateContentAsync(client, slug);
        var (versionId, rowVersion) = await CreateVersionAsync(client, contentId, language);
        return (contentId, versionId, rowVersion);
    }

    public static Task<HttpResponseMessage> SaveAsync(HttpClient client, Guid versionId, string? rowVersion, SaveVersionCommand command)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, $"/admin/versions/{versionId}")
        {
            Content = JsonContent.Create(command, options: JsonSerializerOptions.Web),
        };
        if (rowVersion is not null)
            request.Headers.TryAddWithoutValidation("If-Match", rowVersion);
        return client.SendAsync(request, Ct);
    }

    /// <summary>Zapis, który musi się udać; zwraca nowy <c>rowVersion</c>.</summary>
    public static async Task<string> SaveOkAsync(HttpClient client, Guid versionId, string rowVersion, SaveVersionCommand command)
    {
        var response = await SaveAsync(client, versionId, rowVersion, command);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("rowVersion").GetString()!;
    }

    public static async Task<JsonElement> GetJsonAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    /// <summary>Sprawdza kontrakt błędu: <c>application/problem+json</c>, status i kod; zwraca treść.</summary>
    public static async Task<JsonElement> ShouldBeProblemAsync(this HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.Should().Be(status, text);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        var json = JsonDocument.Parse(text).RootElement;
        json.GetProperty("status").GetInt32().Should().Be((int)status);
        json.GetProperty("code").GetString().Should().Be(code);
        return json;
    }

    /// <summary>422 z błędem o danym kodzie i linii albo polu.</summary>
    public static async Task<JsonElement> ShouldBeValidationErrorAsync(
        this HttpResponseMessage response, string code, int? line = null, string? field = null)
    {
        var json = await response.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "validation_failed");
        var errors = json.GetProperty("errors").EnumerateArray().ToList();
        errors.Any(e => Matches(e, code, line, field)).Should().BeTrue($"oczekiwano błędu {code} (linia {line}, pole {field}) w {json}");
        return json;
    }

    private static bool Matches(JsonElement error, string code, int? line, string? field)
    {
        if (error.GetProperty("code").GetString() != code)
            return false;
        if (line is not null && !(error.TryGetProperty("line", out var l) && l.GetInt32() == line))
            return false;
        return field is null || (error.TryGetProperty("field", out var f) && f.GetString() == field);
    }

    /// <summary>Czas serwera bazy — tym zegarem obieg stempluje publikacje, wycofania i dziennik, a synchronizacja buduje tokeny.</summary>
    public static Task<DateTimeOffset> DatabaseNowAsync(MaterialsAppFixture fixture)
        => fixture.WithCatalogAsync(async db => new DateTimeOffset(DateTime.SpecifyKind(
            await db.Database.SqlQueryRaw<DateTime>("SELECT SYSUTCDATETIME() AS [Value]").SingleAsync(Ct), DateTimeKind.Utc)));

    // --- dane redakcyjne wprost w bazie ---

    public static Task AddTermAsync(MaterialsAppFixture fixture, string code, string language = "pl", bool deleted = false)
        => fixture.WithCatalogAsync(async db =>
        {
            db.Terms.Add(new Term
            {
                Id = Guid.CreateVersion7(), Code = code, Language = language, Name = code, Definition = "Definicja",
                UpdatedAt = DateTimeOffset.UtcNow, IsDeleted = deleted,
            });
            await db.SaveChangesAsync(Ct);
        });

    public static Task AddTagAsync(MaterialsAppFixture fixture, string code, string language = "pl")
        => fixture.WithCatalogAsync(async db =>
        {
            db.Tags.Add(new Tag { Id = Guid.CreateVersion7(), Code = code, Language = language, Name = code });
            await db.SaveChangesAsync(Ct);
        });

    public static Task AddPersonAsync(MaterialsAppFixture fixture, string code, string language = "pl")
        => fixture.WithCatalogAsync(async db =>
        {
            db.People.Add(new Person { Id = Guid.CreateVersion7(), Code = code, Language = language, Name = code });
            await db.SaveChangesAsync(Ct);
        });

    /// <summary>Materiał wprost w bazie (np. cel linku <c>content:</c>).</summary>
    public static Task<Guid> AddContentAsync(MaterialsAppFixture fixture, string slug, bool deleted = false)
        => fixture.WithCatalogAsync(async db =>
        {
            var content = new Content
            {
                Id = Guid.CreateVersion7(), Slug = slug, Type = ContentType.Article,
                CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow, IsDeleted = deleted,
            };
            db.Contents.Add(content);
            await db.SaveChangesAsync(Ct);
            return content.Id;
        });

    public static Task SetStateAsync(MaterialsAppFixture fixture, Guid versionId, VersionState state, bool isMajorChange = false)
        => fixture.WithCatalogAsync(db => db.ContentVersions.Where(v => v.Id == versionId)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.State, state).SetProperty(v => v.IsMajorChange, isMajorChange), Ct));

    public static Task<ContentVersion> LoadVersionAsync(MaterialsAppFixture fixture, Guid versionId)
        => fixture.WithCatalogAsync(db => db.ContentVersions.AsNoTracking()
            .Include(v => v.Experiences).Include(v => v.Tags).Include(v => v.People).Include(v => v.Sources)
            .Include(v => v.FollowUps).Include(v => v.References).Include(v => v.Media)
            .AsSplitQuery()
            .SingleAsync(v => v.Id == versionId, Ct));

    /// <summary>Migawka wersji i jej kolekcji podrzędnych do porównania „przed i po” nieudanym zapisie.</summary>
    public static async Task<string> SnapshotAsync(MaterialsAppFixture fixture, Guid versionId)
    {
        var v = await LoadVersionAsync(fixture, versionId);
        var content = await fixture.WithCatalogAsync(db => db.Contents.AsNoTracking().SingleAsync(c => c.Id == v.ContentId, Ct));
        return JsonSerializer.Serialize(new
        {
            v.Title, v.BodyMarkdown, v.BodyJson, v.BodyText, RowVersion = Convert.ToBase64String(v.RowVersion),
            v.CompletionPercent, v.CompletionMinSec, content.UpdatedAt,
            Experiences = v.Experiences.Select(x => x.ExperienceCode).Order(),
            Tags = v.Tags.Select(x => x.TagCode).Order(),
            People = v.People.Select(x => $"{x.PersonCode}/{x.Role}/{x.Order}").Order(),
            Sources = v.Sources.Select(x => $"{x.Code}/{x.Order}").Order(),
            FollowUps = v.FollowUps.Select(x => $"{x.Kind}/{x.ExternalId}/{x.Order}").Order(),
            References = v.References.Select(x => $"{x.Kind}/{x.ExternalId}/{x.Code}/{x.Placement}").Order(),
            Media = v.Media.Select(x => x.MediaId).Order(),
        });
    }
}
