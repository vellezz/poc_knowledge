using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Materials.Catalog.Application.Features.Versions;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Contracts;
using Materials.Shared.Outbox;
using Materials.Tests.Domain.Markup;
using Materials.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using static Materials.Tests.Integration.Catalog.AdminApi;

namespace Materials.Tests.Integration.Catalog;

[Collection("app")]
public class WorkflowTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _author = fixture.CreateClient(TestIdentity.Admin("author", "autor-1"));
    private readonly HttpClient _reviewer = fixture.CreateClient(TestIdentity.Admin("reviewer", "recenzent-1"));
    private readonly HttpClient _editor = fixture.CreateClient(TestIdentity.Admin("editor", "redaktor-1"));
    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _author.Dispose();
        _reviewer.Dispose();
        _editor.Dispose();
        _operator.Dispose();
        return ValueTask.CompletedTask;
    }

    // --- pomocnicy ---

    private static SaveVersionCommand Publishable(string body = "Treść.", string title = "Sen")
        => Command(body, title) with { Experiences = ["mental"], CompletionPercent = 100 };

    private HttpClient ClientFor(string role) => role switch
    {
        "author" => _author,
        "reviewer" => _reviewer,
        "editor" => _editor,
        "operator" => _operator,
        _ => throw new ArgumentOutOfRangeException(nameof(role)),
    };

    private static Task<HttpResponseMessage> TransitionAsync(HttpClient client, Guid versionId, string to, string? comment = null)
        => client.PostAsJsonAsync($"{Routes.Editorial.Versions}/{versionId}/transitions", new { to, comment }, Ct);

    private static async Task<JsonElement> TransitionOkAsync(HttpClient client, Guid versionId, string to, string? comment = null)
    {
        var response = await TransitionAsync(client, versionId, to, comment);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    /// <summary>Szkic zapisany tak, że da się go opublikować.</summary>
    private async Task<(Guid ContentId, Guid VersionId)> DraftAsync(string slug = "sen", string language = "pl", SaveVersionCommand? command = null)
    {
        var (contentId, versionId, rowVersion) = await CreateDraftAsync(_author, slug, language);
        await SaveOkAsync(_author, versionId, rowVersion, command ?? Publishable());
        return (contentId, versionId);
    }

    private async Task<Guid> NewVersionAsync(Guid contentId, string language = "pl", Guid? fromVersionId = null, SaveVersionCommand? command = null)
    {
        var (versionId, rowVersion) = await CreateVersionAsync(_author, contentId, language, fromVersionId);
        await SaveOkAsync(_author, versionId, rowVersion, command ?? Publishable());
        return versionId;
    }

    private async Task ApproveAsync(Guid versionId)
    {
        await TransitionOkAsync(_author, versionId, "in_review");
        await TransitionOkAsync(_reviewer, versionId, "approved");
    }

    private async Task PublishAsync(Guid versionId)
    {
        await ApproveAsync(versionId);
        await TransitionOkAsync(_editor, versionId, "published");
    }

    private async Task<(Guid ContentId, Guid VersionId)> ApprovedAsync(string slug = "sen", string language = "pl", SaveVersionCommand? command = null)
    {
        var (contentId, versionId) = await DraftAsync(slug, language, command);
        await ApproveAsync(versionId);
        return (contentId, versionId);
    }

    private async Task<(Guid ContentId, Guid VersionId)> PublishedAsync(string slug = "sen", string language = "pl", SaveVersionCommand? command = null)
    {
        var (contentId, versionId) = await ApprovedAsync(slug, language, command);
        await TransitionOkAsync(_editor, versionId, "published");
        return (contentId, versionId);
    }

    /// <summary>Wersja wprost w bazie (do układów, których API nie pozwala zbudować, np. dwie zatwierdzone w jednym języku).</summary>
    private Task<Guid> InsertVersionAsync(
        Guid contentId, string language, int versionNo, VersionState state, bool major = false, DateOnly? reviewDueAt = null)
        => fixture.WithCatalogAsync(async db =>
        {
            var version = new ContentVersion
            {
                Id = Guid.CreateVersion7(), ContentId = contentId, Language = language, VersionNo = versionNo, State = state,
                Title = $"Wersja {versionNo}", BodyMarkdown = "Treść.", BodyJson = "{}", BodyText = "Treść.",
                BodyFormatVersion = 1, BodySchemaVersion = 1, CompletionPercent = 100, IsMajorChange = major,
                ReviewDueAt = reviewDueAt, PublishedAt = state == VersionState.Published ? DateTimeOffset.UtcNow : null,
            };
            version.Experiences.Add(new ContentVersionExperience { Id = Guid.CreateVersion7(), ExperienceCode = "mental" });
            db.ContentVersions.Add(version);
            await db.SaveChangesAsync(Ct);
            return version.Id;
        });

    private Task<List<WorkflowLog>> TransitionLogsAsync(Guid versionId)
        => fixture.WithCatalogAsync(db => db.WorkflowLogs.AsNoTracking()
            .Where(l => l.VersionId == versionId && l.FromState != null).OrderBy(l => l.At).ToListAsync(Ct));

    private async Task<List<T>> OutboxAsync<T>() where T : class
    {
        var rows = await fixture.WithCatalogAsync(db => db.Set<OutboxMessage>().AsNoTracking()
            .Where(m => m.Type == typeof(T).Name).OrderBy(m => m.CreatedAt).ToListAsync(Ct));
        return [.. rows.Select(r => JsonSerializer.Deserialize<T>(r.Payload, JsonSerializerOptions.Web)!)];
    }

    private Task<int> OutboxCountAsync() => fixture.WithCatalogAsync(db => db.Set<OutboxMessage>().CountAsync(Ct));

    private Task<VersionState> StateAsync(Guid versionId)
        => fixture.WithCatalogAsync(db => db.ContentVersions.Where(v => v.Id == versionId).Select(v => v.State).SingleAsync(Ct));

    // --- ścieżka i dziennik ---

    [Fact]
    public async Task The_full_path_writes_three_log_rows_and_sets_PublishedAt()
    {
        var (_, versionId) = await DraftAsync();
        var before = DateTimeOffset.UtcNow;

        await TransitionOkAsync(_author, versionId, "in_review");
        await TransitionOkAsync(_reviewer, versionId, "approved");
        var published = await TransitionOkAsync(_editor, versionId, "published");

        published.GetProperty("state").GetString().Should().Be("published");
        var logs = await TransitionLogsAsync(versionId);
        logs.Select(l => (l.FromState, l.ToState, l.UserId)).Should().Equal(
            (VersionState.Draft, VersionState.InReview, "autor-1"),
            (VersionState.InReview, VersionState.Approved, "recenzent-1"),
            (VersionState.Approved, VersionState.Published, "redaktor-1"));
        logs.Should().OnlyContain(l => l.SubjectKind == SubjectKind.Content && l.At >= before.AddSeconds(-1) && l.At <= DateTimeOffset.UtcNow);
        var version = await LoadVersionAsync(fixture, versionId);
        version.State.Should().Be(VersionState.Published);
        version.PublishedAt.Should().NotBeNull();
        version.PublishedAt!.Value.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
        version.PublishedAt.Value.Offset.Should().Be(TimeSpan.Zero);
        published.GetProperty("rowVersion").GetString().Should().Be(Convert.ToBase64String(version.RowVersion));
    }

    [Fact]
    public async Task The_workflow_log_endpoint_lists_the_entries_for_any_panel_role()
    {
        var (_, versionId) = await DraftAsync();
        await TransitionOkAsync(_author, versionId, "in_review", "do oceny");

        var json = await GetJsonAsync(_reviewer, $"{Routes.Editorial.Versions}/{versionId}/workflow-log");

        var items = json.GetProperty("items").EnumerateArray().ToList();
        items.Select(i => (i.GetProperty("fromState").ValueKind, i.GetProperty("toState").GetString()))
            .Should().Equal((JsonValueKind.Null, "draft"), (JsonValueKind.String, "in_review"));
        items[1].GetProperty("fromState").GetString().Should().Be("draft");
        items[1].GetProperty("userId").GetString().Should().Be("autor-1");
        items[1].GetProperty("comment").GetString().Should().Be("do oceny");
        items[1].GetProperty("at").GetDateTimeOffset().Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task Workflow_log_times_are_iso_8601_with_a_zero_offset()
    {
        var (_, versionId) = await DraftAsync();
        await TransitionOkAsync(_author, versionId, "in_review", "do oceny");

        var json = await GetJsonAsync(_reviewer, $"{Routes.Editorial.Versions}/{versionId}/workflow-log");

        json.GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("at").GetString())
            .Should().OnlyContain(at => at!.EndsWith("+00:00", StringComparison.Ordinal) || at.EndsWith('Z'));
    }

    [Fact]
    public async Task The_workflow_log_of_an_unknown_version_is_404()
        => await (await _author.GetAsync($"{Routes.Editorial.Versions}/{Guid.NewGuid()}/workflow-log", Ct))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");

    // --- role i dozwolone przejścia ---

    [Theory]
    [InlineData("draft", "in_review", "author", 200)]
    [InlineData("draft", "in_review", "editor", 200)]
    [InlineData("draft", "in_review", "operator", 200)]
    [InlineData("draft", "in_review", "reviewer", 403)]
    [InlineData("in_review", "approved", "reviewer", 200)]
    [InlineData("in_review", "approved", "operator", 200)]
    [InlineData("in_review", "approved", "author", 403)]
    [InlineData("in_review", "approved", "editor", 403)]
    [InlineData("in_review", "draft", "reviewer", 200)]
    [InlineData("in_review", "draft", "operator", 200)]
    [InlineData("in_review", "draft", "author", 403)]
    [InlineData("in_review", "draft", "editor", 403)]
    [InlineData("approved", "published", "editor", 200)]
    [InlineData("approved", "published", "operator", 200)]
    [InlineData("approved", "published", "author", 403)]
    [InlineData("approved", "published", "reviewer", 403)]
    [InlineData("approved", "draft", "editor", 200)]
    [InlineData("approved", "draft", "operator", 200)]
    [InlineData("approved", "draft", "author", 403)]
    [InlineData("approved", "draft", "reviewer", 403)]
    [InlineData("published", "withdrawn", "editor", 200)]
    [InlineData("published", "withdrawn", "operator", 200)]
    [InlineData("published", "withdrawn", "author", 403)]
    [InlineData("published", "withdrawn", "reviewer", 403)]
    public async Task Roles_are_enforced_per_transition(string from, string to, string role, int expected)
    {
        var (_, versionId) = await DraftAsync();
        await SetStateAsync(fixture, versionId, EnumParse(from));

        var response = await TransitionAsync(ClientFor(role), versionId, to, "powód");

        if (expected == 403)
        {
            await response.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
            (await StateAsync(versionId)).Should().Be(EnumParse(from));
            (await TransitionLogsAsync(versionId)).Should().BeEmpty();
        }
        else
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
            (await StateAsync(versionId)).Should().Be(EnumParse(to));
        }
    }

    private static VersionState EnumParse(string text) => Materials.Catalog.Domain.Common.EnumText.Parse<VersionState>(text);

    [Theory]
    [InlineData("draft", "approved")]
    [InlineData("draft", "published")]
    [InlineData("draft", "withdrawn")]
    [InlineData("draft", "draft")]
    [InlineData("in_review", "published")]
    [InlineData("in_review", "withdrawn")]
    [InlineData("in_review", "in_review")]
    [InlineData("approved", "in_review")]
    [InlineData("approved", "withdrawn")]
    [InlineData("approved", "approved")]
    [InlineData("published", "draft")]
    [InlineData("published", "in_review")]
    [InlineData("published", "approved")]
    [InlineData("published", "published")]
    [InlineData("withdrawn", "draft")]
    [InlineData("withdrawn", "in_review")]
    [InlineData("withdrawn", "approved")]
    [InlineData("withdrawn", "published")]
    [InlineData("withdrawn", "withdrawn")]
    public async Task Other_transitions_are_409_invalid_transition_even_for_the_operator(string from, string to)
    {
        var (_, versionId) = await DraftAsync();
        await SetStateAsync(fixture, versionId, EnumParse(from));

        var response = await TransitionAsync(_operator, versionId, to, "powód");

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "invalid_transition");
        (await StateAsync(versionId)).Should().Be(EnumParse(from));
        (await TransitionLogsAsync(versionId)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("nieznany")]
    [InlineData("InReview")]
    [InlineData("")]
    [InlineData(null)]
    public async Task An_unknown_target_state_is_422(string? to)
    {
        var (_, versionId) = await DraftAsync();

        var response = await TransitionAsync(_operator, versionId, to!);

        await response.ShouldBeValidationErrorAsync("invalid_value", field: "to");
    }

    [Fact]
    public async Task A_transition_of_an_unknown_version_is_404()
        => await (await TransitionAsync(_operator, Guid.NewGuid(), "in_review"))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");

    [Fact]
    public async Task A_reader_token_without_a_panel_role_is_403_and_an_anonymous_call_is_401()
    {
        var (_, versionId) = await DraftAsync();
        using var reader = fixture.CreateClient(TestIdentity.Reader("u1", "mental", "pl"));

        (await TransitionAsync(reader, versionId, "in_review")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var anonymous = fixture.CreateAnonymousClient();
        (await TransitionAsync(anonymous, versionId, "in_review")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // --- komentarze ---

    [Fact]
    public async Task Rejecting_requires_a_comment_and_stores_it_in_ReviewComment_and_the_log()
    {
        var (_, versionId) = await DraftAsync();
        await TransitionOkAsync(_author, versionId, "in_review");

        foreach (var blank in new string?[] { null, "", "   " })
        {
            await (await TransitionAsync(_reviewer, versionId, "draft", blank))
                .ShouldBeValidationErrorAsync("required", field: "comment");
        }

        (await StateAsync(versionId)).Should().Be(VersionState.InReview);
        await TransitionOkAsync(_reviewer, versionId, "draft", "Dodaj źródła.");

        var version = await LoadVersionAsync(fixture, versionId);
        version.State.Should().Be(VersionState.Draft);
        version.ReviewComment.Should().Be("Dodaj źródła.");
        var logs = await TransitionLogsAsync(versionId);
        logs.Last().Comment.Should().Be("Dodaj źródła.");
        (await GetJsonAsync(_author, $"{Routes.Editorial.Versions}/{versionId}")).GetProperty("reviewComment").GetString().Should().Be("Dodaj źródła.");
    }

    [Fact]
    public async Task ReviewComment_is_cleared_when_the_version_goes_to_review_again()
    {
        var (_, versionId) = await DraftAsync();
        await TransitionOkAsync(_author, versionId, "in_review");
        await TransitionOkAsync(_reviewer, versionId, "draft", "Popraw.");

        await TransitionOkAsync(_author, versionId, "in_review");

        (await LoadVersionAsync(fixture, versionId)).ReviewComment.Should().BeNull();
    }

    [Fact]
    public async Task Any_transition_may_carry_an_optional_comment_that_lands_in_the_log()
    {
        var (_, versionId) = await DraftAsync();

        await TransitionOkAsync(_author, versionId, "in_review", "Gotowe do oceny.");
        await TransitionOkAsync(_reviewer, versionId, "approved");

        var logs = await TransitionLogsAsync(versionId);
        logs.Select(l => l.Comment).Should().Equal("Gotowe do oceny.", null);
        (await LoadVersionAsync(fixture, versionId)).ReviewComment.Should().BeNull("komentarz zatwierdzenia nie jest uwagą recenzji");
    }

    [Fact]
    public async Task Sending_an_approved_version_back_to_draft_keeps_the_optional_comment_only_in_the_log()
    {
        var (_, versionId) = await ApprovedAsync();

        await TransitionOkAsync(_editor, versionId, "draft", "Jeszcze poprawka.");

        (await StateAsync(versionId)).Should().Be(VersionState.Draft);
        (await TransitionLogsAsync(versionId)).Last().Comment.Should().Be("Jeszcze poprawka.");
    }

    // --- publikacja i zdarzenia ---

    [Fact]
    public async Task Publishing_writes_ContentPublished_to_the_outbox_with_language_experiences_tags_and_major_flag()
    {
        await AddTagAsync(fixture, "sen-tag");
        var (contentId, versionId) = await ApprovedAsync("sen", "pl",
            Publishable() with { Experiences = ["mental", "fizjo"], Tags = ["sen-tag"], IsMajorChange = true });
        var before = DateTimeOffset.UtcNow;

        await TransitionOkAsync(_editor, versionId, "published");

        var events = await OutboxAsync<ContentPublished>();
        var published = events.Should().ContainSingle().Subject;
        published.ContentId.Should().Be(contentId);
        published.VersionId.Should().Be(versionId);
        published.Slug.Should().Be("sen");
        published.Language.Should().Be("pl");
        published.ContentType.Should().Be("article");
        published.Experiences.Should().BeEquivalentTo(["mental", "fizjo"]);
        published.Tags.Should().BeEquivalentTo(["sen-tag"]);
        published.IsMajorChange.Should().BeTrue();
        published.EventId.Should().NotBeEmpty();
        published.OccurredAt.Should().BeOnOrAfter(before.AddSeconds(-1)).And.BeOnOrBefore(DateTimeOffset.UtcNow);
        (await OutboxAsync<ContentWithdrawn>()).Should().BeEmpty();
        (await fixture.WithCatalogAsync(db => db.Set<OutboxMessage>().Where(m => m.SentAt != null).CountAsync(Ct))).Should().Be(0);
    }

    [Fact]
    public async Task Withdrawing_writes_ContentWithdrawn_and_the_content_has_no_published_version_afterwards()
    {
        var (contentId, versionId) = await PublishedAsync("sen", "pl");

        await TransitionOkAsync(_editor, versionId, "withdrawn", "błąd merytoryczny");

        var events = await OutboxAsync<ContentWithdrawn>();
        var withdrawn = events.Should().ContainSingle().Subject;
        (withdrawn.ContentId, withdrawn.Slug, withdrawn.VersionId, withdrawn.Language).Should().Be((contentId, "sen", versionId, "pl"));
        withdrawn.EventId.Should().NotBeEmpty();
        (await StateAsync(versionId)).Should().Be(VersionState.Withdrawn);
        (await TransitionLogsAsync(versionId)).Last().Comment.Should().Be("błąd merytoryczny");
        (await fixture.WithCatalogAsync(db => db.ContentVersions.CountAsync(v => v.ContentId == contentId && v.State == VersionState.Published, Ct)))
            .Should().Be(0);
    }

    [Fact]
    public async Task A_withdrawn_version_cannot_be_transitioned_further()
    {
        var (_, versionId) = await PublishedAsync();
        await TransitionOkAsync(_editor, versionId, "withdrawn");
        var outbox = await OutboxCountAsync();

        foreach (var to in new[] { "draft", "in_review", "approved", "published" })
        {
            await (await TransitionAsync(_operator, versionId, to, "x")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "invalid_transition");
        }

        (await OutboxCountAsync()).Should().Be(outbox);
    }

    [Fact]
    public async Task Publishing_a_second_version_supersedes_the_first_without_a_withdrawn_event_and_leaves_other_languages_alone()
    {
        var (contentId, pl1) = await PublishedAsync("sen", "pl");
        var enVersion = await NewVersionAsync(contentId, "en", pl1);
        await PublishAsync(enVersion);
        var pl2 = await NewVersionAsync(contentId, "pl", pl1);
        await ApproveAsync(pl2);
        var outboxBefore = await OutboxCountAsync();

        await TransitionOkAsync(_editor, pl2, "published");

        (await StateAsync(pl1)).Should().Be(VersionState.Withdrawn);
        (await StateAsync(pl2)).Should().Be(VersionState.Published);
        (await StateAsync(enVersion)).Should().Be(VersionState.Published, "publikacja po polsku nie rusza wersji angielskiej");
        var superseded = (await TransitionLogsAsync(pl1)).Last();
        (superseded.FromState, superseded.ToState, superseded.Comment, superseded.UserId)
            .Should().Be((VersionState.Published, VersionState.Withdrawn, "superseded", "redaktor-1"));
        (await OutboxCountAsync()).Should().Be(outboxBefore + 1);
        (await OutboxAsync<ContentPublished>()).Select(e => e.VersionId).Should().Contain(pl2).And.HaveCount(3);
        (await OutboxAsync<ContentWithdrawn>()).Should().BeEmpty();
        (await fixture.WithCatalogAsync(db => db.ContentVersions.CountAsync(v => v.ContentId == contentId && v.State == VersionState.Published, Ct)))
            .Should().Be(2, "po jednej opublikowanej wersji na język");
    }

    [Fact]
    public async Task Publishing_in_english_does_not_touch_the_polish_version()
    {
        var (contentId, pl) = await PublishedAsync("sen", "pl");
        var en = await NewVersionAsync(contentId, "en");

        await PublishAsync(en);

        (await StateAsync(pl)).Should().Be(VersionState.Published);
        (await StateAsync(en)).Should().Be(VersionState.Published);
        (await TransitionLogsAsync(pl)).Select(l => l.ToState)
            .Should().Equal(VersionState.InReview, VersionState.Approved, VersionState.Published);
    }

    [Fact]
    public async Task A_version_can_only_be_published_from_approved()
    {
        var (_, versionId) = await DraftAsync();

        await (await TransitionAsync(_editor, versionId, "published")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "invalid_transition");
        await TransitionOkAsync(_author, versionId, "in_review");
        await (await TransitionAsync(_editor, versionId, "published")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "invalid_transition");
    }

    // --- blokady publikacji ---

    [Fact]
    public async Task Publishing_without_an_experience_is_409_experience_required()
    {
        var (_, versionId) = await ApprovedAsync("sen", "pl", Publishable() with { Experiences = [] });

        await (await TransitionAsync(_editor, versionId, "published")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "experience_required");

        await AssertNothingPublishedAsync(versionId);
    }

    [Fact]
    public async Task Publishing_without_a_completion_condition_is_409_completion_condition_required()
    {
        var (_, versionId) = await ApprovedAsync("sen", "pl", Publishable() with { CompletionPercent = null });

        await (await TransitionAsync(_editor, versionId, "published")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "completion_condition_required");

        await AssertNothingPublishedAsync(versionId);
    }

    [Fact]
    public async Task The_experience_guard_is_checked_before_the_completion_guard()
    {
        var (_, versionId) = await ApprovedAsync("sen", "pl", Publishable() with { Experiences = [], CompletionPercent = null });

        await (await TransitionAsync(_editor, versionId, "published")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "experience_required");
    }

    [Fact]
    public async Task A_reference_required_for_completion_satisfies_the_completion_condition()
    {
        var command = Publishable() with
        {
            CompletionPercent = null,
            FollowUps = [new FollowUpItem("quiz", SampleIds.SenQuiz1, "Quiz", null, true)],
        };
        var (_, versionId) = await ApprovedAsync("sen", "pl", command);

        await TransitionOkAsync(_editor, versionId, "published");

        (await StateAsync(versionId)).Should().Be(VersionState.Published);
    }

    [Fact]
    public async Task A_dictionary_entry_removed_after_save_is_409_broken_reference_with_errors()
    {
        await AddTermAsync(fixture, "melatonina");
        var (_, versionId) = await ApprovedAsync("sen", "pl", Publishable("Za sen odpowiada [melatonina](term:melatonina).\n"));
        await fixture.WithCatalogAsync(db => db.Terms.Where(t => t.Code == "melatonina").ExecuteDeleteAsync(Ct));

        var response = await TransitionAsync(_editor, versionId, "published");

        var json = await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "broken_reference");
        json.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("code").GetString()).Should().Contain("unknown_term");
        await AssertNothingPublishedAsync(versionId);
    }

    [Fact]
    public async Task A_linked_content_deleted_after_save_and_a_removed_tag_are_409_broken_reference()
    {
        await AddTagAsync(fixture, "t1");
        var target = await AddContentAsync(fixture, "drzemki");
        var (_, versionId) = await ApprovedAsync("sen", "pl",
            Publishable("Zobacz [drzemki](content:drzemki).\n") with { Tags = ["t1"] });
        await fixture.WithCatalogAsync(db => db.Contents.Where(c => c.Id == target).ExecuteUpdateAsync(s => s.SetProperty(c => c.IsDeleted, true), Ct));
        await fixture.WithCatalogAsync(db => db.Tags.Where(t => t.Code == "t1").ExecuteDeleteAsync(Ct));

        var response = await TransitionAsync(_editor, versionId, "published");

        var json = await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "broken_reference");
        json.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("code").GetString())
            .Should().Contain(["unknown_content", "unknown_tag"]);
        await AssertNothingPublishedAsync(versionId);
    }

    [Fact]
    public async Task A_removed_experience_is_409_broken_reference()
    {
        await fixture.WithCatalogAsync(async db =>
        {
            db.Experiences.Add(new Experience { Code = "chwilowe", Name = "Chwilowe" });
            await db.SaveChangesAsync(Ct);
        });
        var (_, versionId) = await ApprovedAsync("sen", "pl", Publishable() with { Experiences = ["chwilowe"] });
        await fixture.WithCatalogAsync(db => db.Experiences.Where(e => e.Code == "chwilowe").ExecuteDeleteAsync(Ct));

        var response = await TransitionAsync(_editor, versionId, "published");

        var json = await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "broken_reference");
        json.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("code").GetString()).Should().Contain("unknown_experience");
    }

    private async Task AssertNothingPublishedAsync(Guid versionId)
    {
        (await StateAsync(versionId)).Should().Be(VersionState.Approved);
        (await TransitionLogsAsync(versionId)).Select(l => l.ToState).Should().Equal(VersionState.InReview, VersionState.Approved);
        (await OutboxCountAsync()).Should().Be(0);
    }

    // --- wyścigi ---

    [Fact]
    public async Task Two_parallel_publications_of_the_same_content_and_language_never_leave_two_published_versions()
    {
        var (contentId, first) = await ApprovedAsync();
        var second = await InsertVersionAsync(contentId, "pl", 2, VersionState.Approved);

        var responses = await Task.WhenAll(TransitionAsync(_editor, first, "published"), TransitionAsync(_operator, second, "published"));

        responses.Select(r => r.StatusCode).Should().OnlyContain(s => s == HttpStatusCode.OK || s == HttpStatusCode.Conflict);
        responses.Should().Contain(r => r.StatusCode == HttpStatusCode.OK);
        var published = await fixture.WithCatalogAsync(db => db.ContentVersions
            .Where(v => v.ContentId == contentId && v.State == VersionState.Published).Select(v => v.Id).ToListAsync(Ct));
        published.Should().HaveCount(1);
        (await OutboxAsync<ContentPublished>()).Should().HaveCount(responses.Count(r => r.StatusCode == HttpStatusCode.OK));
    }

    /// <summary>Serwis obiegu na własnym kontekście z interceptorem (poza kontenerem DI aplikacji).</summary>
    private (CatalogWriteSide Db, CatalogWriteSide.WorkflowCommands Service) ServiceWith(IInterceptor interceptor)
    {
        var db = CatalogWriteSide.Create(fixture, interceptor);
        return (db, db.Workflow);
    }

    [Fact]
    public async Task A_publication_that_loses_to_the_unique_index_after_a_competing_commit_is_409_concurrency_conflict()
    {
        var (contentId, first) = await ApprovedAsync();
        var second = await InsertVersionAsync(contentId, "pl", 2, VersionState.Approved);
        var gate = new PauseBeforeFirstUpdate();
        var (db, service) = ServiceWith(gate);
        await using var _ = db;

        // B: sprawdził, że nic nie jest opublikowane, i stoi tuż przed zajęciem swojej wersji.
        var publishB = Task.Run(() => service.TransitionAsync(second, VersionState.Published, null, "redaktor-b", "editor", Ct), Ct);
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);

        // A: pełna publikacja przez HTTP wygrywa.
        await TransitionOkAsync(_editor, first, "published");

        gate.Release.SetResult();
        var resultB = await publishB.WaitAsync(TimeSpan.FromSeconds(30), Ct);

        resultB.IsSuccess.Should().BeFalse();
        resultB.Failure!.Code.Should().Be("concurrency_conflict");
        (await StateAsync(first)).Should().Be(VersionState.Published);
        (await StateAsync(second)).Should().Be(VersionState.Approved, "przegrany wyścig niczego nie zmienia");
        (await TransitionLogsAsync(second)).Should().BeEmpty();
        (await OutboxAsync<ContentPublished>()).Select(e => e.VersionId).Should().Equal(first);
    }

    [Fact]
    public async Task A_publication_whose_predecessor_was_withdrawn_in_the_meantime_is_409_and_changes_nothing()
    {
        var (contentId, first) = await PublishedAsync();
        var second = await InsertVersionAsync(contentId, "pl", 2, VersionState.Approved);
        var gate = new PauseBeforeFirstUpdate();
        var (db, service) = ServiceWith(gate);
        await using var _ = db;

        // B: widział first jako opublikowaną i stoi tuż przed jej wycofaniem.
        var publishB = Task.Run(() => service.TransitionAsync(second, VersionState.Published, null, "redaktor-b", "editor", Ct), Ct);
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);

        await TransitionOkAsync(_editor, first, "withdrawn");

        gate.Release.SetResult();
        var resultB = await publishB.WaitAsync(TimeSpan.FromSeconds(30), Ct);

        resultB.IsSuccess.Should().BeFalse();
        resultB.Failure!.Code.Should().Be("concurrency_conflict");
        (await StateAsync(first)).Should().Be(VersionState.Withdrawn);
        (await StateAsync(second)).Should().Be(VersionState.Approved);
        (await TransitionLogsAsync(first)).Select(l => l.Comment).Should().NotContain("superseded");
        (await OutboxAsync<ContentWithdrawn>()).Should().ContainSingle();
        (await OutboxAsync<ContentPublished>()).Should().ContainSingle("tylko pierwotna publikacja");
    }

    [Fact]
    public async Task Two_parallel_approvals_of_the_same_version_give_one_success_and_one_invalid_transition()
    {
        var (_, versionId) = await DraftAsync();
        await TransitionOkAsync(_author, versionId, "in_review");

        var responses = await Task.WhenAll(TransitionAsync(_reviewer, versionId, "approved"), TransitionAsync(_operator, versionId, "approved"));

        responses.Select(r => r.StatusCode).Order().Should().Equal(HttpStatusCode.OK, HttpStatusCode.Conflict);
        await responses.Single(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBeProblemAsync(HttpStatusCode.Conflict, "invalid_transition");
        (await TransitionLogsAsync(versionId)).Where(l => l.ToState == VersionState.Approved).Should().ContainSingle();
    }

    [Fact]
    public async Task A_transition_claiming_a_version_gone_stale_in_the_meantime_is_409_invalid_transition()
    {
        var (_, versionId) = await DraftAsync();
        var gate = new PauseBeforeFirstUpdate();
        var (db, service) = ServiceWith(gate);
        await using var _ = db;

        var submitB = Task.Run(() => service.TransitionAsync(versionId, VersionState.InReview, null, "autor-b", "author", Ct), Ct);
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        await TransitionOkAsync(_author, versionId, "in_review");

        gate.Release.SetResult();
        var resultB = await submitB.WaitAsync(TimeSpan.FromSeconds(30), Ct);

        resultB.Failure!.Code.Should().Be("invalid_transition");
        (await TransitionLogsAsync(versionId)).Should().ContainSingle();
    }

    /// <summary>Wstrzymuje pierwsze polecenie UPDATE (zajęcie wiersza) do zwolnienia bramki.</summary>
    private sealed class PauseBeforeFirstUpdate : DbCommandInterceptor
    {
        private int _paused;

        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.TrimStart().StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase)
                && Interlocked.Exchange(ref _paused, 1) == 0)
            {
                Reached.SetResult();
                await Release.Task;
            }

            return result;
        }
    }

    // --- pełny cykl i nieaktualne tłumaczenia ---

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_new_version_of_a_published_content_supersedes_it_and_stales_translations_only_when_major(bool major)
    {
        var (contentId, v1) = await PublishedAsync("sen", "pl");
        var translation = await NewVersionAsync(contentId, "en", v1);
        (await GetJsonAsync(_author, $"{Routes.Editorial.Versions}/{translation}")).GetProperty("isStale").GetBoolean().Should().BeFalse();

        var (v2, rowVersion) = await CreateVersionAsync(_author, contentId, "pl", v1);
        (await GetJsonAsync(_author, $"{Routes.Editorial.Versions}/{v2}")).GetProperty("sourceVersionId").ValueKind.Should().Be(JsonValueKind.Null);
        await SaveOkAsync(_author, v2, rowVersion, Publishable("Nowa treść.") with { IsMajorChange = major });
        await TransitionOkAsync(_author, v2, "in_review");
        await TransitionOkAsync(_reviewer, v2, "approved");
        await TransitionOkAsync(_editor, v2, "published");

        (await StateAsync(v1)).Should().Be(VersionState.Withdrawn);
        (await TransitionLogsAsync(v1)).Last().Comment.Should().Be("superseded");
        (await StateAsync(v2)).Should().Be(VersionState.Published);
        (await TransitionLogsAsync(v2)).Select(l => l.ToState).Should().Equal(VersionState.InReview, VersionState.Approved, VersionState.Published);
        var detail = await GetJsonAsync(_author, $"{Routes.Editorial.Versions}/{translation}");
        detail.GetProperty("isStale").GetBoolean().Should().Be(major);
        (await GetJsonAsync(_author, $"{Routes.Editorial.Contents}/{contentId}")).GetProperty("versions").EnumerateArray()
            .Single(v => v.GetProperty("id").GetGuid() == translation).GetProperty("isStale").GetBoolean().Should().Be(major);
        (await OutboxAsync<ContentPublished>()).Last().IsMajorChange.Should().Be(major);
    }

    [Fact]
    public async Task A_published_version_stays_immutable()
    {
        var (_, versionId) = await PublishedAsync();
        var rowVersion = (await GetJsonAsync(_author, $"{Routes.Editorial.Versions}/{versionId}")).GetProperty("rowVersion").GetString();

        var response = await SaveAsync(_author, versionId, rowVersion, Publishable("Zmiana."));

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "version_not_editable");
    }

    // --- review-due ---

    [Fact]
    public async Task Review_due_lists_only_published_versions_of_live_contents_up_to_the_date_ordered_by_due_date()
    {
        var due = new (string Slug, VersionState State, string Due, bool Deleted)[]
        {
            ("c-late", VersionState.Published, "2026-03-10", false),
            ("c-early", VersionState.Published, "2026-01-05", false),
            ("c-mid", VersionState.Published, "2026-02-01", false),
            ("c-future", VersionState.Published, "2027-01-01", false),
            ("c-draft", VersionState.Draft, "2026-01-01", false),
            ("c-withdrawn", VersionState.Withdrawn, "2026-01-02", false),
            ("c-deleted", VersionState.Published, "2026-01-03", true),
        };
        var ids = new Dictionary<string, (Guid Content, Guid Version)>();
        foreach (var (slug, state, day, deleted) in due)
        {
            var contentId = await AddContentAsync(fixture, slug, deleted);
            ids[slug] = (contentId, await InsertVersionAsync(contentId, "pl", 1, state, reviewDueAt: DateOnly.Parse(day)));
        }
        var noDate = await AddContentAsync(fixture, "c-nodate");
        await InsertVersionAsync(noDate, "pl", 1, VersionState.Published);

        var json = await GetJsonAsync(_reviewer, $"{Routes.Editorial.ReviewDue}?before=2026-03-10");

        var items = json.GetProperty("items").EnumerateArray().ToList();
        items.Select(i => i.GetProperty("slug").GetString()).Should().Equal("c-early", "c-mid", "c-late");
        items[0].GetProperty("contentId").GetGuid().Should().Be(ids["c-early"].Content);
        items[0].GetProperty("versionId").GetGuid().Should().Be(ids["c-early"].Version);
        items[0].GetProperty("language").GetString().Should().Be("pl");
        items[0].GetProperty("title").GetString().Should().Be("Wersja 1");
        items[0].GetProperty("reviewDueAt").GetString().Should().Be("2026-01-05");
        json.GetProperty("nextCursor").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Review_due_pages_by_cursor_and_defaults_the_date_to_today()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        foreach (var (slug, days) in new[] { ("a", -3), ("b", -2), ("c", -1), ("d", 1) })
        {
            var contentId = await AddContentAsync(fixture, slug);
            await InsertVersionAsync(contentId, "pl", 1, VersionState.Published, reviewDueAt: today.AddDays(days));
        }

        var page1 = await GetJsonAsync(_author, $"{Routes.Editorial.ReviewDue}?limit=2");
        var cursor = page1.GetProperty("nextCursor").GetString();
        var page2 = await GetJsonAsync(_author, $"{Routes.Editorial.ReviewDue}?limit=2&cursor={Uri.EscapeDataString(cursor!)}");

        page1.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("slug").GetString()).Should().Equal("a", "b");
        page2.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("slug").GetString()).Should().Equal("c");
        page2.GetProperty("nextCursor").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Review_due_pages_through_equal_due_dates_by_id()
    {
        var day = DateOnly.Parse("2026-05-05");
        for (var i = 0; i < 5; i++)
        {
            var contentId = await AddContentAsync(fixture, $"same-{i}");
            await InsertVersionAsync(contentId, "pl", 1, VersionState.Published, reviewDueAt: day);
        }

        var seen = new List<string?>();
        string? cursor = null;
        do
        {
            var url = $"{Routes.Editorial.ReviewDue}?before=2026-05-05&limit=2" + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}");
            var page = await GetJsonAsync(_author, url);
            seen.AddRange(page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("slug").GetString()));
            cursor = page.GetProperty("nextCursor").GetString();
        }
        while (cursor is not null);

        seen.Should().BeEquivalentTo(["same-0", "same-1", "same-2", "same-3", "same-4"]).And.OnlyHaveUniqueItems();
    }

    [Theory]
    [InlineData($"{Routes.Editorial.ReviewDue}?before=jutro", "invalid_parameter")]
    [InlineData($"{Routes.Editorial.ReviewDue}?before=2026-13-45", "invalid_parameter")]
    [InlineData($"{Routes.Editorial.ReviewDue}?cursor=%25%25", "invalid_cursor")]
    [InlineData($"{Routes.Editorial.ReviewDue}?limit=0", "invalid_parameter")]
    public async Task Review_due_rejects_malformed_parameters_with_400(string url, string code)
        => await (await _author.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, code);

    // --- compare ---

    [Fact]
    public async Task Compare_returns_both_versions_in_the_shape_of_the_version_endpoint()
    {
        var (contentId, v1) = await PublishedAsync("sen", "pl", Publishable("Pierwsza treść."));
        var v2 = await NewVersionAsync(contentId, "pl", v1, Publishable("Druga treść."));

        var json = await GetJsonAsync(_reviewer, $"{Routes.Editorial.Versions}/compare?left={v1}&right={v2}");

        var left = await GetJsonAsync(_reviewer, $"{Routes.Editorial.Versions}/{v1}");
        var right = await GetJsonAsync(_reviewer, $"{Routes.Editorial.Versions}/{v2}");
        json.GetProperty("left").GetRawText().Should().Be(left.GetRawText());
        json.GetProperty("right").GetRawText().Should().Be(right.GetRawText());
        json.GetProperty("left").GetProperty("bodyMarkdown").GetString().Should().Be("Pierwsza treść.");
        json.GetProperty("right").GetProperty("bodyMarkdown").GetString().Should().Be("Druga treść.");
    }

    [Fact]
    public async Task Compare_of_versions_of_different_contents_is_400_different_content()
    {
        var (_, a) = await DraftAsync("a");
        var (_, b) = await DraftAsync("b");

        await (await _author.GetAsync($"{Routes.Editorial.Versions}/compare?left={a}&right={b}", Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "different_content");
    }

    [Fact]
    public async Task Compare_with_an_unknown_or_deleted_version_is_404_and_without_a_parameter_400()
    {
        var (_, a) = await DraftAsync("a");
        var (deletedContent, b) = await DraftAsync("b");
        (await _operator.DeleteAsync($"{Routes.Editorial.Contents}/{deletedContent}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        await (await _author.GetAsync($"{Routes.Editorial.Versions}/compare?left={a}&right={Guid.NewGuid()}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await _author.GetAsync($"{Routes.Editorial.Versions}/compare?left={a}&right={b}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await _author.GetAsync($"{Routes.Editorial.Versions}/compare?left={a}", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_parameter");
    }

    // --- miękkie usuwanie ---

    [Fact]
    public async Task Deleting_a_content_with_a_quiz_check_is_409_quiz_reference_exists_with_the_quiz_ids()
    {
        var command = Publishable() with { FollowUps = [new FollowUpItem("quiz", SampleIds.SenQuiz1, "Quiz", null, false)] };
        var (contentId, _) = await DraftAsync("sen", "pl", command);

        var response = await _operator.DeleteAsync($"{Routes.Editorial.Contents}/{contentId}", Ct);

        var json = await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "quiz_reference_exists");
        json.GetProperty("codes").EnumerateArray().Select(c => c.GetString()).Should().Equal(SampleIds.SenQuiz1);
        (await fixture.WithCatalogAsync(db => db.Contents.CountAsync(c => c.Id == contentId, Ct))).Should().Be(1);
    }

    [Fact]
    public async Task A_quiz_check_blocks_deletion_in_any_non_withdrawn_version_but_not_once_withdrawn_and_suggestions_do_not_count()
    {
        var withQuiz = Publishable() with { FollowUps = [new FollowUpItem("quiz", SampleIds.SenQuiz1, "Quiz", null, false)] };
        var (contentId, versionId) = await PublishedAsync("sen", "pl", withQuiz);
        var (_, suggestOnly) = await DraftAsync("inny", "pl", Publishable() with { FollowUps = [new FollowUpItem("quiz", SampleIds.SenQuiz1, "Quiz", "suggests", false)] });
        var otherContent = await fixture.WithCatalogAsync(db => db.ContentVersions.Where(v => v.Id == suggestOnly).Select(v => v.ContentId).SingleAsync(Ct));

        await (await _operator.DeleteAsync($"{Routes.Editorial.Contents}/{contentId}", Ct)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "quiz_reference_exists");
        (await _operator.DeleteAsync($"{Routes.Editorial.Contents}/{otherContent}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await TransitionOkAsync(_editor, versionId, "withdrawn");
        (await _operator.DeleteAsync($"{Routes.Editorial.Contents}/{contentId}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Deleting_withdraws_published_versions_in_every_language_with_events_and_hides_the_content()
    {
        var (contentId, pl) = await PublishedAsync("sen", "pl");
        var en = await NewVersionAsync(contentId, "en", pl);
        await PublishAsync(en);
        var draftPl = await NewVersionAsync(contentId, "pl", pl);
        var other = await DraftAsync("inny");

        var response = await _operator.DeleteAsync($"{Routes.Editorial.Contents}/{contentId}", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var content = await fixture.WithCatalogAsync(db => db.Contents.IgnoreQueryFilters().SingleAsync(c => c.Id == contentId, Ct));
        content.IsDeleted.Should().BeTrue();
        (await StateAsync(pl)).Should().Be(VersionState.Withdrawn);
        (await StateAsync(en)).Should().Be(VersionState.Withdrawn);
        (await StateAsync(draftPl)).Should().Be(VersionState.Draft, "wersje niepublikowane zostają jak były");
        foreach (var id in new[] { pl, en })
        {
            var log = (await TransitionLogsAsync(id)).Last();
            (log.FromState, log.ToState, log.Comment, log.UserId).Should().Be((VersionState.Published, VersionState.Withdrawn, "deleted", "operator-1"));
        }
        var events = await OutboxAsync<ContentWithdrawn>();
        events.Select(e => (e.VersionId, e.Language, e.Slug, e.ContentId)).Should().BeEquivalentTo(
            [(pl, "pl", "sen", contentId), (en, "en", "sen", contentId)]);
        events.Select(e => e.EventId).Should().OnlyHaveUniqueItems();
        (await OutboxAsync<ContentWithdrawn>()).Should().HaveCount(2);

        var list = await GetJsonAsync(_author, Routes.Editorial.Contents);
        list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("slug").GetString()).Should().Equal("inny");
        (await _author.GetAsync($"{Routes.Editorial.Contents}/{contentId}", Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        other.ContentId.Should().NotBe(contentId);
    }

    [Fact]
    public async Task After_deletion_the_versions_can_no_longer_be_read_edited_or_transitioned()
    {
        var (contentId, versionId) = await DraftAsync();
        var rowVersion = (await GetJsonAsync(_author, $"{Routes.Editorial.Versions}/{versionId}")).GetProperty("rowVersion").GetString();
        (await _operator.DeleteAsync($"{Routes.Editorial.Contents}/{contentId}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await _author.GetAsync($"{Routes.Editorial.Versions}/{versionId}", Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SaveAsync(_author, versionId, rowVersion, Publishable("Zmiana."))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        await (await TransitionAsync(_operator, versionId, "in_review")).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        (await _author.GetAsync($"{Routes.Editorial.Versions}/{versionId}/workflow-log", Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _author.PostAsJsonAsync($"{Routes.Editorial.Contents}/{contentId}/versions", new { language = "en" }, Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await StateAsync(versionId)).Should().Be(VersionState.Draft);
    }

    [Fact]
    public async Task Deleting_an_unknown_or_already_deleted_content_is_404()
    {
        var (contentId, _) = await DraftAsync();
        (await _operator.DeleteAsync($"{Routes.Editorial.Contents}/{contentId}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        await (await _operator.DeleteAsync($"{Routes.Editorial.Contents}/{contentId}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await _operator.DeleteAsync($"{Routes.Editorial.Contents}/{Guid.NewGuid()}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        (await OutboxCountAsync()).Should().Be(0);
    }

    [Theory]
    [InlineData("author")]
    [InlineData("reviewer")]
    [InlineData("editor")]
    public async Task Only_the_operator_may_delete(string role)
    {
        var (contentId, _) = await DraftAsync();

        await (await ClientFor(role).DeleteAsync($"{Routes.Editorial.Contents}/{contentId}", Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");

        (await fixture.WithCatalogAsync(db => db.Contents.CountAsync(c => c.Id == contentId, Ct))).Should().Be(1);
    }

    [Theory]
    [InlineData(VersionState.Draft, false, true)]
    [InlineData(VersionState.InReview, false, true)]
    [InlineData(VersionState.Approved, false, true)]
    [InlineData(VersionState.Published, false, true)]
    [InlineData(VersionState.Withdrawn, false, false)]
    [InlineData(VersionState.Published, true, false)]
    public async Task A_lesson_in_a_live_course_version_blocks_deletion_with_used_in_course(VersionState courseState, bool courseDeleted, bool blocks)
    {
        var (contentId, _) = await DraftAsync();
        var courseId = Guid.CreateVersion7();
        await fixture.WithCatalogAsync(async db =>
        {
            var now = DateTimeOffset.UtcNow;
            var course = new Course { Id = courseId, Slug = "kurs", CreatedAt = now, UpdatedAt = now, IsDeleted = courseDeleted };
            var courseVersion = new CourseVersion { Id = Guid.CreateVersion7(), CourseId = courseId, Language = "pl", VersionNo = 1, State = courseState, Title = "Kurs" };
            var module = new CourseModule { Id = Guid.CreateVersion7(), CourseVersionId = courseVersion.Id, Order = 1, Title = "Moduł" };
            db.AddRange(course, courseVersion, module, new Lesson { Id = Guid.CreateVersion7(), CourseModuleId = module.Id, Order = 1, ContentId = contentId });
            await db.SaveChangesAsync(Ct);
        });

        var response = await _operator.DeleteAsync($"{Routes.Editorial.Contents}/{contentId}", Ct);

        if (blocks)
        {
            var json = await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "used_in_course");
            json.GetProperty("courseIds").EnumerateArray().Select(c => c.GetGuid()).Should().Equal(courseId);
            (await fixture.WithCatalogAsync(db => db.Contents.CountAsync(c => c.Id == contentId, Ct))).Should().Be(1);
        }
        else
        {
            response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }
    }

    [Fact]
    public async Task A_blocked_deletion_changes_nothing()
    {
        var command = Publishable() with { FollowUps = [new FollowUpItem("quiz", SampleIds.SenQuiz1, "Quiz", null, false)] };
        var (contentId, versionId) = await PublishedAsync("sen", "pl", command);
        var outbox = await OutboxCountAsync();

        await (await _operator.DeleteAsync($"{Routes.Editorial.Contents}/{contentId}", Ct)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "quiz_reference_exists");

        (await StateAsync(versionId)).Should().Be(VersionState.Published);
        (await OutboxCountAsync()).Should().Be(outbox);
        (await fixture.WithCatalogAsync(db => db.Contents.CountAsync(c => c.Id == contentId, Ct))).Should().Be(1);
    }
}
