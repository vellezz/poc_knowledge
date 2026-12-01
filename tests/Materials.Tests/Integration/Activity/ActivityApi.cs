using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Materials.Tests.Integration.Activity;

/// <summary>Zdarzenie klienta tak, jak wysyła je aplikacja (pola <c>null</c> są pomijane w JSON).</summary>
internal sealed record Ev(
    Guid? ClientEventId, string? Type, DateTimeOffset? OccurredAt,
    Guid? ContentId = null, Guid? VersionId = null, int? ProgressPercent = null, int? Position = null, int? TimeSpentSecDelta = null,
    string? BlockId = null, string? ItemId = null, bool? Done = null, int? Rating = null,
    Guid? CourseId = null, Guid? CourseVersionId = null, Guid? LessonId = null);

/// <summary>Materiał w katalogu (wprost w bazie) z jedną wersją do testów aktywności.</summary>
internal sealed record SeededContent(Guid ContentId, Guid VersionId, string Language);

/// <summary>Wysyłanie partii zdarzeń i przygotowanie materiałów dla testów modułu Aktywność.</summary>
internal static class ActivityApi
{
    public static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static readonly DateTimeOffset T0 = new(2026, 11, 1, 10, 0, 0, TimeSpan.Zero);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Treść (kształt <c>BodyJson</c>) z jedną listą do odhaczania <c>l1</c> (pozycje <c>i1</c>, <c>i2</c>).</summary>
    public const string ChecklistBody = """
        {"schemaVersion":1,"blocks":[{"type":"paragraph","id":"a1","spans":[],"fallbackText":""},
        {"type":"checklist","id":"l1","title":"Przed snem","items":[{"id":"i1","spans":[]},{"id":"i2","spans":[]}],"fallbackText":""}]}
        """;

    public static HttpClient User(this MaterialsAppFixture fixture, string userId = "user-1", string experience = "mental")
        => fixture.CreateClient(TestIdentity.Reader(userId, experience, "pl"));

    public static Ev Opened(SeededContent c, DateTimeOffset at, Guid? id = null)
        => new(id ?? Guid.NewGuid(), "content_opened", at, c.ContentId, c.VersionId);

    public static Ev Progress(SeededContent c, DateTimeOffset at, int? percent = null, int? position = null, int? delta = null, Guid? id = null)
        => new(id ?? Guid.NewGuid(), "progress", at, c.ContentId, c.VersionId, percent, position, delta);

    public static Ev Check(SeededContent c, DateTimeOffset at, string blockId, string itemId, bool done, Guid? id = null)
        => new(id ?? Guid.NewGuid(), "checklist_item", at, c.ContentId, c.VersionId, BlockId: blockId, ItemId: itemId, Done: done);

    public static Ev Rate(SeededContent c, DateTimeOffset at, int rating, Guid? id = null)
        => new(id ?? Guid.NewGuid(), "rating", at, c.ContentId, Rating: rating);

    public static Ev Favorite(SeededContent c, DateTimeOffset at, bool added = true, Guid? id = null)
        => new(id ?? Guid.NewGuid(), added ? "favorite_added" : "favorite_removed", at, c.ContentId);

    public static Task<HttpResponseMessage> SendAsync(HttpClient client, object body)
        => client.PostAsync(Routes.Me.Events, JsonContent.Create(body, options: Json), Ct);

    /// <summary>Partia, która musi zostać przyjęta (200); zwraca listę wyników w kolejności żądania.</summary>
    public static async Task<List<EventResult>> PostAsync(this HttpClient client, params Ev[] events)
    {
        var response = await SendAsync(client, new { events });
        var text = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, text);
        return [.. JsonDocument.Parse(text).RootElement.GetProperty("results").EnumerateArray().Select(EventResult.From)];
    }

    public static Task<SeededContent> SeedContentAsync(
        MaterialsAppFixture fixture, string slug, string language = "pl", string experience = "mental",
        VersionState state = VersionState.Published, bool everPublished = true, bool deleted = false,
        string? body = null, params Guid[] requiredQuizzes)
        => fixture.WithCatalogAsync(async db =>
        {
            var content = new Content
            {
                Id = Guid.CreateVersion7(), Slug = slug, Type = ContentType.Article,
                CreatedAt = T0, UpdatedAt = T0, IsDeleted = deleted,
            };
            var version = NewVersion(language, state, everPublished, body, experience, requiredQuizzes);
            content.Versions.Add(version);
            db.Contents.Add(content);
            await db.SaveChangesAsync(Ct);
            return new SeededContent(content.Id, version.Id, language);
        });

    /// <summary>Kolejna wersja istniejącego materiału (np. tłumaczenie <c>en</c>).</summary>
    public static Task<SeededContent> AddVersionAsync(
        MaterialsAppFixture fixture, Guid contentId, string language, string experience = "mental", int versionNo = 1)
        => fixture.WithCatalogAsync(async db =>
        {
            var version = NewVersion(language, VersionState.Published, true, null, experience, []);
            version.ContentId = contentId;
            version.VersionNo = versionNo;
            db.ContentVersions.Add(version);
            await db.SaveChangesAsync(Ct);
            return new SeededContent(contentId, version.Id, language);
        });

    /// <summary>Wersja materiału do wstawienia wprost w bazie; domyślny warunek ukończenia: 90% i 60 s.</summary>
    internal static ContentVersion NewVersion(
        string language, VersionState state, bool everPublished, string? body, string experience, Guid[] requiredQuizzes,
        int? completionPercent = 90, int? completionMinSec = 60)
    {
        var version = new ContentVersion
        {
            Id = Guid.CreateVersion7(), Language = language, VersionNo = 1, State = state, Title = "Materiał",
            PublishedAt = everPublished ? T0 : null, CompletionPercent = completionPercent, CompletionMinSec = completionMinSec,
            BodyMarkdown = string.Empty, BodyJson = body ?? ChecklistBody, BodyText = string.Empty,
            BodyFormatVersion = 1, BodySchemaVersion = 1,
        };
        version.Experiences.Add(new ContentVersionExperience { Id = Guid.CreateVersion7(), ExperienceCode = experience });
        version.References.AddRange(requiredQuizzes.Select(q => new ContentVersionReference
        {
            Id = Guid.CreateVersion7(), Kind = ReferenceKind.Quiz, ExternalId = q, Placement = ReferencePlacement.Body,
            Role = ReferenceRole.Checks, RequiredForCompletion = true,
        }));
        return version;
    }

    public static Task<Materials.Activity.Infrastructure.Persistence.ReadModel.UserContentState> StateAsync(MaterialsAppFixture fixture, string userId, Guid contentId)
        => fixture.WithActivityAsync(db => db.UserContentStates.AsNoTracking().SingleAsync(s => s.UserId == userId && s.ContentId == contentId, Ct));

    /// <summary>Wiadomości outboxa Aktywności danego typu (payload jako JSON).</summary>
    public static Task<List<JsonElement>> OutboxAsync(MaterialsAppFixture fixture, string type)
        => fixture.WithActivityAsync(async db => (await db.OutboxMessages.AsNoTracking()
                .Where(m => m.Type == type).OrderBy(m => m.CreatedAt).ThenBy(m => m.Id).Select(m => m.Payload).ToListAsync(Ct))
            .Select(p => JsonDocument.Parse(p).RootElement).ToList());

    public static Task<int> OutboxCountAsync(MaterialsAppFixture fixture)
        => fixture.WithActivityAsync(db => db.OutboxMessages.CountAsync(Ct));
}

internal sealed record EventResult(Guid ClientEventId, string Status, string? Reason)
{
    public static EventResult From(JsonElement e) => new(
        e.GetProperty("clientEventId").GetGuid(),
        e.GetProperty("status").GetString()!,
        e.TryGetProperty("reason", out var r) ? r.GetString() : null);

    public static EventResult Applied(Guid id) => new(id, "applied", null);

    public static EventResult Duplicate(Guid id) => new(id, "duplicate", null);

    public static EventResult Ignored(Guid id, string reason) => new(id, "ignored", reason);
}
