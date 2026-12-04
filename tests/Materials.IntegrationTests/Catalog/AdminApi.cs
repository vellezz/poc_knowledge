using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Materials.Application.Features.ContentVersions.SaveVersion;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Persons;
using Materials.Domain.Tags;
using Materials.Domain.Terms;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Materials.IntegrationTests.Catalog;

internal static class AdminApi
{
    public static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static string SamplePath => Path.Combine(AppContext.BaseDirectory, "Samples", "sample.md");

    public static string Sample => File.ReadAllText(SamplePath);

    public static SaveVersionInput Command(string body = "", string title = "Sen") => new(
        Title: title, Summary: null, DurationSec: null, Level: null, AgeBand: null,
        ReviewDueAt: null, IsMajorChange: false,
        CompletionPercent: null, CompletionMinSec: null,
        MinAppVersion: null, AllowOffline: false, OfflineSizeBytes: null,
        BodyMarkdown: body,
        Experiences: [], Tags: [], Persons: [], Sources: [], FollowUps: []);

    public static async Task<Guid> CreateContentAsync(HttpClient client, string slug, string type = "article")
    {
        var response = await client.PostAsJsonAsync(Routes.Editorial.Contents, new { slug, type }, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
    }

    public static async Task<(Guid Id, string RowVersion)> CreateVersionAsync(
        HttpClient client, Guid contentId, string language = "pl", Guid? fromVersionId = null)
    {
        var response = await client.PostAsJsonAsync($"{Routes.Editorial.Contents}/{contentId}/versions", new { language, fromVersionId }, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        return (json.GetProperty("id").GetGuid(), json.GetProperty("rowVersion").GetString()!);
    }

    public static async Task<(Guid ContentId, Guid VersionId, string RowVersion)> CreateDraftAsync(
        HttpClient client, string slug = "sen", string language = "pl")
    {
        var contentId = await CreateContentAsync(client, slug);
        var (versionId, rowVersion) = await CreateVersionAsync(client, contentId, language);
        return (contentId, versionId, rowVersion);
    }

    public static Task<HttpResponseMessage> SaveAsync(HttpClient client, Guid versionId, string? rowVersion, SaveVersionInput command)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, $"{Routes.Editorial.Versions}/{versionId}")
        {
            Content = JsonContent.Create(command, options: JsonSerializerOptions.Web),
        };
        if (rowVersion is not null)
            request.Headers.TryAddWithoutValidation("If-Match", rowVersion);
        return client.SendAsync(request, Ct);
    }

    public static async Task<string> SaveOkAsync(HttpClient client, Guid versionId, string rowVersion, SaveVersionInput command)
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

    public static async Task<JsonElement> ShouldBeProblemAsync(this HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var json = await response.ShouldBeProblemWithStatusAsync(status);
        json.GetProperty("code").GetString().Should().Be(code);
        return json;
    }

    // A problem raised by the framework (authentication, scope, routing, body size, unhandled exception) carries the code of its status.
    public static Task<JsonElement> ShouldBeProblemAsync(this HttpResponseMessage response, HttpStatusCode status)
        => response.ShouldBeProblemAsync(status, status switch
        {
            HttpStatusCode.Unauthorized => "unauthorized",
            HttpStatusCode.Forbidden => "forbidden",
            HttpStatusCode.NotFound => "not_found",
            HttpStatusCode.RequestEntityTooLarge => "payload_too_large",
            HttpStatusCode.InternalServerError => "internal_error",
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Nie ma kodu frameworka dla tego statusu."),
        });

    private static async Task<JsonElement> ShouldBeProblemWithStatusAsync(this HttpResponseMessage response, HttpStatusCode status)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.Should().Be(status, text);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        var json = JsonDocument.Parse(text).RootElement;
        json.GetProperty("status").GetInt32().Should().Be((int)status);
        return json;
    }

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
        if (line is not null && !(error.TryGetProperty("line", out var l) && l.ValueKind == JsonValueKind.Number && l.GetInt32() == line))
            return false;
        return field is null || (error.TryGetProperty("field", out var f) && f.GetString() == field);
    }

    public static Task AddTermAsync(MaterialsAppFixture fixture, string code, string language = "pl", bool deleted = false)
        => fixture.WithTestDbAsync(async db =>
        {
            db.Seed<Term>(new { Code = code, Language = language, Name = code, Definition = "Definicja", UpdatedAt = DateTimeOffset.UtcNow, IsDeleted = deleted });
            await db.SaveChangesAsync(Ct);
        });

    public static Task AddTagAsync(MaterialsAppFixture fixture, string code, string language = "pl")
        => fixture.WithTestDbAsync(async db =>
        {
            db.Seed<Tag>(new { Code = code, Language = language, Name = code });
            await db.SaveChangesAsync(Ct);
        });

    public static Task AddPersonAsync(MaterialsAppFixture fixture, string code, string language = "pl")
        => fixture.WithTestDbAsync(async db =>
        {
            db.Seed<Person>(new { Code = code, Language = language, Name = code });
            await db.SaveChangesAsync(Ct);
        });

    public static Task<Guid> AddContentAsync(MaterialsAppFixture fixture, string slug, bool deleted = false)
        => fixture.WithTestDbAsync(async db =>
        {
            var content = db.Seed<Content>(new
            {
                Slug = slug, Type = ContentType.Article, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow, IsDeleted = deleted,
            });
            await db.SaveChangesAsync(Ct);
            return content.Id.Value;
        });

    public static Task SetStateAsync(MaterialsAppFixture fixture, Guid versionId, VersionState state, bool isMajorChange = false)
        => fixture.WithTestDbAsync(db => db.ContentVersions.Where(v => v.Id == ContentVersionId.From(versionId))
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.State, state).SetProperty(v => v.IsMajorChange, isMajorChange), Ct));

    public static async Task<StoredContentVersion> LoadVersionAsync(MaterialsAppFixture fixture, Guid versionId)
        => new(await fixture.WithTestDbAsync(db => db.ContentVersions.IgnoreQueryFilters().AsNoTracking()
            .Include(v => v.Experiences).Include(v => v.Tags).Include(v => v.People).Include(v => v.Sources)
            .Include(v => v.FollowUps).Include(v => v.References).Include(v => v.Media)
            .AsSplitQuery()
            .SingleAsync(v => v.Id == ContentVersionId.From(versionId), Ct)));

    public static async Task<string> SnapshotAsync(MaterialsAppFixture fixture, Guid versionId)
    {
        var v = await LoadVersionAsync(fixture, versionId);
        var content = await fixture.WithTestDbAsync(db => db.Contents.IgnoreQueryFilters().AsNoTracking().SingleAsync(c => c.Id == ContentId.From(v.ContentId), Ct));
        return JsonSerializer.Serialize(new
        {
            v.Title, v.BodyMarkdown, v.BodyJson, v.BodyText, RowVersion = v.RowVersion,
            v.CompletionPercent, v.CompletionMinSec, content.UpdatedAt,
            Experiences = v.Experiences.Select(x => x.Code).Order(),
            Tags = v.Tags.Select(x => x.Code).Order(),
            People = v.People.Select(x => $"{x.Code}/{x.Role}/{x.Order}").Order(),
            Sources = v.Sources.Select(x => $"{x.Code}/{x.Order}").Order(),
            FollowUps = v.FollowUps.Select(x => $"{x.Kind}/{x.ExternalId}/{x.Order}").Order(),
            References = v.References.Select(x => $"{x.Kind}/{x.ExternalId}/{x.Code}/{x.Placement}").Order(),
            Media = v.Media.Select(x => x.MediaId).Order(),
        });
    }
}
