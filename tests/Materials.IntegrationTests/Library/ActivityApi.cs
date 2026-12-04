using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Progress;
using Materials.Infrastructure.Persistence;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Materials.IntegrationTests.Library;

internal sealed record Ev(
    Guid? ClientEventId, string? Type, DateTimeOffset? OccurredAt,
    Guid? ContentId = null, Guid? VersionId = null, int? ProgressPercent = null, int? Position = null, int? TimeSpentSecDelta = null,
    string? BlockId = null, string? ItemId = null, bool? Done = null, int? Rating = null,
    Guid? CourseId = null, Guid? CourseVersionId = null, Guid? LessonId = null);

internal sealed record SeededContent(Guid ContentId, Guid VersionId, string Language);

internal static class ActivityApi
{
    public static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static readonly DateTimeOffset T0 = new(2026, 11, 1, 10, 0, 0, TimeSpan.Zero);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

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

    public static async Task<List<EventResult>> PostAsync(this HttpClient client, params Ev[] events)
    {
        var response = await SendAsync(client, new { events });
        var text = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, text);
        return [.. JsonDocument.Parse(text).RootElement.GetProperty("results").EnumerateArray().Select(EventResult.From)];
    }

    public static async Task<List<EventResult>> PostRetryingAsync(this HttpClient client, params Ev[] events)
    {
        for (var attempt = 1; ; attempt++)
        {
            var response = await SendAsync(client, new { events });
            var text = await response.Content.ReadAsStringAsync(Ct);
            if (response.StatusCode == HttpStatusCode.ServiceUnavailable && attempt <= MaxBatchResends)
            {
                text.Should().Contain("retry_later");
                await Task.Delay(20 * attempt, Ct);
                continue;
            }

            response.StatusCode.Should().Be(HttpStatusCode.OK, text);
            return [.. JsonDocument.Parse(text).RootElement.GetProperty("results").EnumerateArray().Select(EventResult.From)];
        }
    }

    public const int MaxBatchResends = 10;

    public static Task<SeededContent> SeedContentAsync(
        MaterialsAppFixture fixture, string slug, string language = "pl", string experience = "mental",
        VersionState state = VersionState.Published, bool everPublished = true, bool deleted = false,
        (string BlockId, string ItemId)[]? checklist = null, params Guid[] requiredQuizzes)
        => fixture.WithTestDbAsync(async db =>
        {
            var content = db.Seed<Content>(new { Slug = slug, Type = ContentType.Article, CreatedAt = T0, UpdatedAt = T0, IsDeleted = deleted });
            var version = AddVersion(db, content.Id.Value, language, state, everPublished, checklist, experience, requiredQuizzes);
            await db.SaveChangesAsync(Ct);
            return new SeededContent(content.Id.Value, version.Id.Value, language);
        });

    public static Task<SeededContent> AddVersionAsync(
        MaterialsAppFixture fixture, Guid contentId, string language, string experience = "mental", int versionNo = 1)
        => fixture.WithTestDbAsync(async db =>
        {
            var version = AddVersion(db, contentId, language, VersionState.Published, true, null, experience, [], versionNo: versionNo);
            await db.SaveChangesAsync(Ct);
            return new SeededContent(contentId, version.Id.Value, language);
        });

    internal static ContentVersion AddVersion(
        MaterialsDbContext db, Guid contentId, string language, VersionState state, bool everPublished,
        (string BlockId, string ItemId)[]? checklist, string experience,
        Guid[] requiredQuizzes, int? completionPercent = 90, int? completionMinSec = 60, int versionNo = 1, string title = "Materiał")
    {
        var version = db.Seed<ContentVersion>(new
        {
            ContentId = contentId, Language = language, VersionNo = versionNo, State = state, Title = title,
            PublishedAt = everPublished ? T0 : (DateTimeOffset?)null,
            Completion = new { Percent = completionPercent, MinSec = completionMinSec },
            Body = new { Markdown = string.Empty, Json = ChecklistBody, Text = string.Empty, FormatVersion = 1, SchemaVersion = 1 },
        });
        db.Seed<VersionExperience>(new { VersionId = version.Id, Code = experience });
        foreach (var (blockId, itemId) in checklist ?? [("l1", "i1"), ("l1", "i2")])
            db.Seed<VersionChecklistItem>(new { VersionId = version.Id, BlockId = blockId, ItemId = itemId });

        foreach (var quiz in requiredQuizzes)
        {
            db.Seed<VersionReference>(new
            {
                VersionId = version.Id, Kind = ReferenceKind.Quiz, ExternalId = (Guid?)quiz, Placement = ReferencePlacement.Body,
                Role = (ReferenceRole?)ReferenceRole.Checks, RequiredForCompletion = true,
            });
        }

        return version;
    }

    public static Task<ContentProgress> StateAsync(MaterialsAppFixture fixture, string userId, Guid contentId)
        => fixture.WithTestDbAsync(db => db.ContentProgresses.AsNoTracking().SingleAsync(s => s.UserId == UserId.Create(userId).Ok() && s.ContentId == contentId, Ct));

    public static Task<List<JsonElement>> OutboxAsync(MaterialsAppFixture fixture, string type) => fixture.OutboxAsync(type);

    public static Task<int> OutboxCountAsync(MaterialsAppFixture fixture) => fixture.OutboxCountAsync();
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
