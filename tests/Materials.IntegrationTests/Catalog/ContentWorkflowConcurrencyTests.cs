using System.Net;
using System.Text.Json;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read.Models;
using Materials.Contracts;
using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.Features.ContentVersions.PublishVersion;
using Materials.Application.Features.ContentVersions.SaveVersion;
using Materials.Infrastructure.Outbox;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.IntegrationTests.Catalog.AdminApi;
using static Materials.IntegrationTests.Catalog.RaceHarness;
using Actions = Materials.IntegrationTests.Infrastructure.Routes.Editorial.VersionActions;

namespace Materials.IntegrationTests.Catalog;

/// <summary>
/// Niezmienniki obiegu wersji materiału pod współbieżnością, na prawdziwej bazie (domyślny READ COMMITTED) i przez HTTP:
/// najwyżej jedna opublikowana wersja w linii języka, żadnej opublikowanej wersji usuniętego materiału, dokładnie jeden
/// zwycięzca wyścigu operacji na tej samej wersji, dokładnie jedno zdarzenie i jeden wpis dziennika na faktyczną zmianę
/// stanu, przegrani dostają 409 (albo 404 po usunięciu), nigdy 5xx. Testy nie zakładają, jak baza to rozstrzyga.
/// </summary>
[Collection("app")]
public class ContentWorkflowConcurrencyTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private const int Contenders = 8;

    private static readonly string[] LostRace = ["invalid_transition", "concurrency_conflict"];

    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));
    private readonly HttpClient _editor = fixture.CreateClient(TestIdentity.Admin("editor", "redaktor-1"));

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _operator.Dispose();
        _editor.Dispose();
        return ValueTask.CompletedTask;
    }

    // --- pomocnicy ---

    /// <summary>Materiał z wersją doprowadzoną ścieżką <paramref name="path"/> (stany docelowe kolejnych operacji).</summary>
    private async Task<(Guid ContentId, Guid VersionId)> VersionAsync(string slug, params string[] path)
    {
        var (contentId, versionId, rowVersion) = await CreateDraftAsync(_operator, slug);
        await SaveOkAsync(_operator, versionId, rowVersion, Command("Treść.") with { Experiences = ["mental"], CompletionPercent = 100 });
        foreach (var to in path)
        {
            (await VersionWorkflow.TransitionAsync(_operator, versionId, to, "powód")).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        return (contentId, versionId);
    }

    private Task<(Guid ContentId, Guid VersionId)> ApprovedAsync(string slug = "sen") => VersionAsync(slug, "in_review", "approved");

    /// <summary>Kolejna wersja linii wprost w bazie: API pozwala na jedną otwartą wersję, a wyścig publikacji potrzebuje kilku zatwierdzonych.</summary>
    private Task<Guid> InsertVersionAsync(Guid contentId, int versionNo, VersionState state, Guid? id = null)
        => fixture.WithTestDbAsync(async db =>
        {
            var version = new ContentVersionRow
            {
                Id = id ?? Guid.CreateVersion7(), ContentId = contentId, Language = "pl", VersionNo = versionNo, State = state,
                Title = $"Wersja {versionNo}", BodyMarkdown = "Treść.", BodyJson = "{}", BodyText = "Treść.",
                BodyFormatVersion = 1, BodySchemaVersion = 1, CompletionPercent = 100,
                PublishedAt = state == VersionState.Published ? DateTimeOffset.UtcNow : null,
            };
            version.Experiences.Add(new ContentVersionExperienceRow { Id = Guid.CreateVersion7(), ExperienceCode = "mental" });
            db.ContentVersions.Add(version);
            await db.SaveChangesAsync(Ct);
            return version.Id;
        });

    private Task<VersionState> StateAsync(Guid versionId)
        => fixture.WithTestDbAsync(db => db.ContentVersions.Where(v => v.Id == versionId).Select(v => v.State).SingleAsync(Ct));

    private Task<List<Guid>> PublishedAsync(Guid contentId)
        => fixture.WithTestDbAsync(db => db.ContentVersions
            .Where(v => v.ContentId == contentId && v.State == VersionState.Published).Select(v => v.Id).ToListAsync(Ct));

    /// <summary>Wpisy dziennika wersji o przejściach (bez utworzenia szkicu), w kolejności zapisu.</summary>
    private Task<List<WorkflowLogRow>> LogsAsync(Guid versionId)
        => fixture.WithTestDbAsync(db => db.WorkflowLogs.AsNoTracking()
            .Where(l => l.VersionId == versionId && l.FromState != null).OrderBy(l => l.At).ThenBy(l => l.Id).ToListAsync(Ct));

    private async Task<List<T>> OutboxAsync<T>() where T : class
    {
        var rows = await fixture.WithWriteModelAsync(db => db.Set<OutboxMessage>().AsNoTracking()
            .Where(m => m.Type == typeof(T).Name).OrderBy(m => m.CreatedAt).ThenBy(m => m.Id).ToListAsync(Ct));
        return [.. rows.Select(r => JsonSerializer.Deserialize<T>(r.Payload, JsonSerializerOptions.Web)!)];
    }

    private Task<bool> IsDeletedAsync(Guid contentId)
        => fixture.WithTestDbAsync(db => db.Contents.IgnoreQueryFilters().Where(c => c.Id == contentId).Select(c => c.IsDeleted).SingleAsync(Ct));

    /// <summary>Równoległe wywołania startujące razem (osobne wątki, wspólny sygnał).</summary>
    private static async Task<HttpResponseMessage[]> TogetherAsync(params Func<Task<HttpResponseMessage>>[] calls)
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var running = calls.Select(call => Task.Run(async () =>
        {
            await start.Task;
            return await call();
        }, Ct)).ToArray();
        start.SetResult();
        return await Task.WhenAll(running);
    }

    /// <summary>Przegrany wyścigu: 409 z kodem błędu stanu albo konfliktu współbieżności.</summary>
    private static async Task ShouldHaveLostAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.Should().Be(HttpStatusCode.Conflict, text);
        LostRace.Should().Contain(JsonDocument.Parse(text).RootElement.GetProperty("code").GetString());
    }

    // --- (1) najwyżej jedna opublikowana wersja w linii języka ---

    [Fact]
    public async Task Parallel_publications_of_different_versions_of_one_line_leave_exactly_one_published()
    {
        var (contentId, first) = await ApprovedAsync();
        var versions = new List<Guid> { first };
        for (var no = 2; no <= Contenders; no++)
        {
            versions.Add(await InsertVersionAsync(contentId, no, VersionState.Approved));
        }

        var responses = await TogetherAsync([.. versions.Select(id => (Func<Task<HttpResponseMessage>>)(() => VersionWorkflow.PostAsync(_editor, id, Actions.Publish)))]);

        var winners = versions.Where((_, i) => responses[i].StatusCode == HttpStatusCode.OK).ToList();
        winners.Should().NotBeEmpty();
        foreach (var lost in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
        {
            await ShouldHaveLostAsync(lost);
        }

        var published = await PublishedAsync(contentId);
        published.Should().ContainSingle("w linii języka jest najwyżej jedna opublikowana wersja");
        winners.Should().Contain(published[0]);
        (await OutboxAsync<ContentPublished>()).Select(e => e.VersionId).Should().BeEquivalentTo(winners, "jedno zdarzenie na każdą faktyczną publikację");
        (await OutboxAsync<ContentWithdrawn>()).Should().BeEmpty("zastąpienie nie jest wycofaniem materiału");
        foreach (var id in versions)
        {
            var state = await StateAsync(id);
            var logs = (await LogsAsync(id)).Where(l => l.FromState is VersionState.Approved or VersionState.Published).ToList();
            if (!winners.Contains(id))
            {
                state.Should().Be(VersionState.Approved, "przegrana publikacja niczego nie zmienia");
                logs.Should().BeEmpty();
            }
            else if (id == published[0])
            {
                logs.Select(l => l.ToState).Should().Equal(VersionState.Published);
            }
            else
            {
                state.Should().Be(VersionState.Withdrawn, "wcześniejszą publikację zastąpiła późniejsza");
                logs.Select(l => (l.ToState, l.Comment)).Should().Equal((VersionState.Published, null), (VersionState.Withdrawn, "superseded"));
            }
        }
    }

    [Fact]
    public async Task Superseding_does_not_depend_on_the_order_of_version_identifiers()
    {
        // Poprzednia opublikowana wersja ma największy możliwy identyfikator, nowa — mniejszy; drugi materiał odwrotnie.
        var (olderFirst, approvedLate) = await ApprovedAsync("a");
        var publishedEarly = await InsertVersionAsync(olderFirst, 2, VersionState.Published, Guid.Parse("00000000-0000-0000-0000-000000000001"));
        var (newerFirst, approvedEarly) = await ApprovedAsync("b");
        var publishedLate = await InsertVersionAsync(newerFirst, 2, VersionState.Published, Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff"));

        (await VersionWorkflow.PostAsync(_editor, approvedLate, Actions.Publish)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await VersionWorkflow.PostAsync(_editor, approvedEarly, Actions.Publish)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await PublishedAsync(olderFirst)).Should().Equal(approvedLate);
        (await PublishedAsync(newerFirst)).Should().Equal(approvedEarly);
        (await StateAsync(publishedEarly), await StateAsync(publishedLate)).Should().Be((VersionState.Withdrawn, VersionState.Withdrawn));
    }

    // --- (3) i (4) wyścig operacji na tej samej wersji: jeden zwycięzca, jedno zdarzenie ---

    public static TheoryData<string, string[], VersionState> SameOperation() => new()
    {
        { Actions.Submit, [], VersionState.InReview },
        { Actions.Approve, ["in_review"], VersionState.Approved },
        { Actions.Reject, ["in_review"], VersionState.Draft },
        { Actions.SendBack, ["in_review", "approved"], VersionState.Draft },
        { Actions.Publish, ["in_review", "approved"], VersionState.Published },
        { Actions.Withdraw, ["in_review", "approved", "published"], VersionState.Withdrawn },
    };

    [Theory]
    [MemberData(nameof(SameOperation))]
    public async Task The_same_operation_sent_in_parallel_changes_the_state_exactly_once(string action, string[] path, VersionState target)
    {
        var (contentId, versionId) = await VersionAsync("sen", path);
        var logsBefore = (await LogsAsync(versionId)).Count;
        var outboxBefore = await fixture.WithWriteModelAsync(db => db.Set<OutboxMessage>().CountAsync(Ct));

        var responses = await TogetherAsync([.. Enumerable.Range(0, Contenders)
            .Select(_ => (Func<Task<HttpResponseMessage>>)(() => VersionWorkflow.PostAsync(_operator, versionId, action, "powód")))]);

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1, "dokładnie jeden zwycięzca");
        foreach (var lost in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
        {
            await ShouldHaveLostAsync(lost);
        }

        (await StateAsync(versionId)).Should().Be(target);
        (await LogsAsync(versionId)).Skip(logsBefore).Select(l => l.ToState).Should().Equal([target], "jeden wpis dziennika na zmianę stanu");
        var expectedEvents = action is Actions.Publish or Actions.Withdraw ? 1 : 0;
        (await fixture.WithWriteModelAsync(db => db.Set<OutboxMessage>().CountAsync(Ct))).Should().Be(outboxBefore + expectedEvents);
        (await PublishedAsync(contentId)).Should().HaveCount(target == VersionState.Published ? 1 : 0);
    }

    [Theory]
    [InlineData(Actions.Approve, Actions.Reject, "in_review")]
    [InlineData(Actions.Publish, Actions.SendBack, "in_review", "approved")]
    public async Task Different_operations_racing_on_one_version_have_exactly_one_winner(string one, string other, params string[] path)
    {
        var (contentId, versionId) = await VersionAsync("sen", path);
        var logsBefore = (await LogsAsync(versionId)).Count;
        string[] actions = [.. Enumerable.Range(0, Contenders).Select(i => i % 2 == 0 ? one : other)];

        var responses = await TogetherAsync([.. actions
            .Select(action => (Func<Task<HttpResponseMessage>>)(() => VersionWorkflow.PostAsync(_operator, versionId, action, "powód")))]);

        var winner = actions.Where((_, i) => responses[i].StatusCode == HttpStatusCode.OK).Should().ContainSingle("dokładnie jeden zwycięzca").Subject;
        foreach (var lost in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
        {
            await ShouldHaveLostAsync(lost);
        }

        var expected = winner switch
        {
            Actions.Approve => VersionState.Approved,
            Actions.Publish => VersionState.Published,
            _ => VersionState.Draft,
        };
        (await StateAsync(versionId)).Should().Be(expected);
        (await LogsAsync(versionId)).Skip(logsBefore).Select(l => l.ToState).Should().Equal(expected);
        (await OutboxAsync<ContentPublished>()).Should().HaveCount(winner == Actions.Publish ? 1 : 0);
        (await PublishedAsync(contentId)).Should().HaveCount(winner == Actions.Publish ? 1 : 0);
    }

    // --- (2) publikacja a równoległe usunięcie materiału ---

    [Fact]
    public async Task A_publication_racing_a_deletion_never_leaves_a_published_version_of_a_deleted_content()
    {
        for (var round = 0; round < 12; round++)
        {
            var (contentId, versionId) = await ApprovedAsync($"sen-{round}");

            var responses = await TogetherAsync(
                () => VersionWorkflow.PostAsync(_editor, versionId, Actions.Publish),
                () => _operator.DeleteAsync($"{Routes.Editorial.Contents}/{contentId}", Ct));
            var (publish, delete) = (responses[0], responses[1]);

            publish.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NotFound, HttpStatusCode.Conflict);
            delete.StatusCode.Should().BeOneOf(HttpStatusCode.NoContent, HttpStatusCode.Conflict);
            var published = publish.StatusCode == HttpStatusCode.OK;
            var deleted = delete.StatusCode == HttpStatusCode.NoContent;
            (published || deleted).Should().BeTrue("ktoś musi wygrać");
            (await IsDeletedAsync(contentId)).Should().Be(deleted);

            var state = await StateAsync(versionId);
            if (deleted)
            {
                state.Should().NotBe(VersionState.Published, "usunięty materiał nie ma opublikowanej wersji");
                state.Should().Be(published ? VersionState.Withdrawn : VersionState.Approved);
            }
            else
            {
                state.Should().Be(VersionState.Published);
            }

            (await OutboxAsync<ContentPublished>()).Count(e => e.VersionId == versionId).Should().Be(published ? 1 : 0);
            (await OutboxAsync<ContentWithdrawn>()).Count(e => e.VersionId == versionId).Should().Be(published && deleted ? 1 : 0,
                "publikacja, którą zdjęło usunięcie, ma swoje wycofanie");
        }
    }

    [Fact]
    public async Task A_deletion_committed_while_a_publication_was_deciding_wins_and_nothing_is_published()
    {
        var (contentId, versionId) = await ApprovedAsync();
        var gate = new PauseBeforeSave();
        await using var host = fixture.WithDbInterceptor(gate);
        using var editor = fixture.CreateClient(TestIdentity.Admin("editor", "redaktor-1"), host);

        var publish = Task.Run(() => VersionWorkflow.PostAsync(editor, versionId, Actions.Publish), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        (await _operator.DeleteAsync($"{Routes.Editorial.Contents}/{contentId}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        gate.Release.SetResult();

        await (await publish.WaitAsync(GateTimeout, Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        (await StateAsync(versionId)).Should().Be(VersionState.Approved);
        (await OutboxAsync<ContentPublished>()).Should().BeEmpty();
        (await LogsAsync(versionId)).Select(l => l.ToState).Should().Equal(VersionState.InReview, VersionState.Approved);
    }

    [Fact]
    public async Task A_deletion_started_while_a_publication_was_committing_withdraws_the_new_publication()
    {
        var (contentId, versionId) = await ApprovedAsync();
        var gate = new PauseBeforeCommit();
        await using var host = fixture.WithDbInterceptor(gate);
        using var editor = fixture.CreateClient(TestIdentity.Admin("editor", "redaktor-1"), host);

        var publish = Task.Run(() => VersionWorkflow.PostAsync(editor, versionId, Actions.Publish), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        var delete = _operator.DeleteAsync($"{Routes.Editorial.Contents}/{contentId}", Ct);
        gate.Release.SetResult();

        (await publish.WaitAsync(GateTimeout, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await delete.WaitAsync(GateTimeout, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await IsDeletedAsync(contentId)).Should().BeTrue();
        (await StateAsync(versionId)).Should().Be(VersionState.Withdrawn);
        (await OutboxAsync<ContentPublished>()).Select(e => e.VersionId).Should().Equal(versionId);
        (await OutboxAsync<ContentWithdrawn>()).Select(e => e.VersionId).Should().Equal(versionId);
    }

    // --- wycofanie a równoległe usunięcie materiału: jedno zdarzenie wycofania ---

    [Fact]
    public async Task A_withdrawal_decided_before_a_committed_deletion_announces_the_withdrawal_once()
    {
        var (contentId, versionId) = await VersionAsync("sen", "in_review", "approved", "published");
        var gate = new PauseBeforeSave();
        await using var host = fixture.WithDbInterceptor(gate);
        using var editor = fixture.CreateClient(TestIdentity.Admin("editor", "redaktor-1"), host);

        var withdraw = Task.Run(() => VersionWorkflow.PostAsync(editor, versionId, Actions.Withdraw), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        (await _operator.DeleteAsync($"{Routes.Editorial.Contents}/{contentId}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        gate.Release.SetResult();

        var response = await withdraw.WaitAsync(GateTimeout, Ct);
        response.StatusCode.Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.Conflict);
        (await StateAsync(versionId)).Should().Be(VersionState.Withdrawn);
        (await OutboxAsync<ContentWithdrawn>()).Select(e => e.VersionId).Should().Equal(versionId);
        (await LogsAsync(versionId)).Count(l => l.ToState == VersionState.Withdrawn).Should().Be(1);
    }

    [Fact]
    public async Task A_deletion_started_while_a_withdrawal_was_committing_announces_the_withdrawal_once()
    {
        var (contentId, versionId) = await VersionAsync("sen", "in_review", "approved", "published");
        var gate = new PauseBeforeCommit();
        await using var host = fixture.WithDbInterceptor(gate);
        using var editor = fixture.CreateClient(TestIdentity.Admin("editor", "redaktor-1"), host);

        var withdraw = Task.Run(() => VersionWorkflow.PostAsync(editor, versionId, Actions.Withdraw), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        var delete = _operator.DeleteAsync($"{Routes.Editorial.Contents}/{contentId}", Ct);
        gate.Release.SetResult();

        (await withdraw.WaitAsync(GateTimeout, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await delete.WaitAsync(GateTimeout, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await IsDeletedAsync(contentId)).Should().BeTrue();
        (await OutboxAsync<ContentWithdrawn>()).Select(e => e.VersionId).Should().Equal(versionId);
        (await LogsAsync(versionId)).Count(l => l.ToState == VersionState.Withdrawn).Should().Be(1);
    }

    // --- przegrana rozstrzygana na świeżym stanie: zmiana między decyzją a zapisem ---

    [Fact]
    public async Task A_publication_that_lost_the_line_to_a_competing_publication_is_decided_again_and_supersedes_it()
    {
        var (contentId, first) = await ApprovedAsync();
        var second = await InsertVersionAsync(contentId, 2, VersionState.Approved);
        var gate = new PauseBeforeSave();
        await using var host = fixture.WithDbInterceptor(gate);
        using var other = fixture.CreateClient(TestIdentity.Admin("editor", "redaktor-b"), host);

        // B zdecydował, że w linii nic nie jest opublikowane, i stoi tuż przed zapisem; A publikuje w całości.
        var publishB = Task.Run(() => VersionWorkflow.PostAsync(other, second, Actions.Publish), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        (await VersionWorkflow.PostAsync(_editor, first, Actions.Publish)).StatusCode.Should().Be(HttpStatusCode.OK);
        gate.Release.SetResult();

        (await publishB.WaitAsync(GateTimeout, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await PublishedAsync(contentId)).Should().Equal(second);
        (await StateAsync(first)).Should().Be(VersionState.Withdrawn);
        var superseded = (await LogsAsync(first)).Last();
        (superseded.ToState, superseded.Comment, superseded.UserId).Should().Be((VersionState.Withdrawn, "superseded", "redaktor-b"));
        (await OutboxAsync<ContentPublished>()).Select(e => e.VersionId).Should().Equal(first, second);
        (await OutboxAsync<ContentWithdrawn>()).Should().BeEmpty();
    }

    [Fact]
    public async Task A_publication_whose_predecessor_was_withdrawn_in_the_meantime_publishes_without_superseding_it_again()
    {
        var (contentId, first) = await VersionAsync("sen", "in_review", "approved", "published");
        var second = await InsertVersionAsync(contentId, 2, VersionState.Approved);
        var gate = new PauseBeforeSave();
        await using var host = fixture.WithDbInterceptor(gate);
        using var other = fixture.CreateClient(TestIdentity.Admin("editor", "redaktor-b"), host);

        // B widział pierwszą wersję jako opublikowaną (do zastąpienia) i stoi tuż przed zapisem; A ją wycofuje.
        var publishB = Task.Run(() => VersionWorkflow.PostAsync(other, second, Actions.Publish), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        (await VersionWorkflow.PostAsync(_editor, first, Actions.Withdraw)).StatusCode.Should().Be(HttpStatusCode.OK);
        gate.Release.SetResult();

        (await publishB.WaitAsync(GateTimeout, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await PublishedAsync(contentId)).Should().Equal(second);
        (await LogsAsync(first)).Where(l => l.ToState == VersionState.Withdrawn).Should().ContainSingle("wersja zeszła raz: przez wycofanie")
            .Which.Comment.Should().NotBe("superseded");
        (await OutboxAsync<ContentWithdrawn>()).Select(e => e.VersionId).Should().Equal(first);
        (await OutboxAsync<ContentPublished>()).Select(e => e.VersionId).Should().Equal(first, second);
    }

    [Fact]
    public async Task An_operation_decided_on_a_state_that_changed_before_its_save_is_refused_by_the_fresh_state()
    {
        var (_, versionId) = await VersionAsync("sen");
        var gate = new PauseBeforeSave();
        await using var host = fixture.WithDbInterceptor(gate);
        using var other = fixture.CreateClient(TestIdentity.Admin("author", "autor-b"), host);

        var submitB = Task.Run(() => VersionWorkflow.PostAsync(other, versionId, Actions.Submit), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        (await VersionWorkflow.PostAsync(_operator, versionId, Actions.Submit)).StatusCode.Should().Be(HttpStatusCode.OK);
        gate.Release.SetResult();

        await (await submitB.WaitAsync(GateTimeout, Ct)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "invalid_transition");
        (await LogsAsync(versionId)).Should().ContainSingle().Which.UserId.Should().Be("operator-1");
    }

    [Fact]
    public async Task A_publication_is_built_from_the_version_as_it_is_saved_not_from_a_stale_read()
    {
        var (_, versionId) = await ApprovedAsync();
        var gate = new PauseBeforeSave();
        await using var host = fixture.WithDbInterceptor(gate);
        using var editor = fixture.CreateClient(TestIdentity.Admin("editor", "redaktor-1"), host);

        // Publikacja policzyła blokady i zdarzenie z odczytanej wersji; zanim zapisała, wersja się zmieniła.
        var publish = Task.Run(() => VersionWorkflow.PostAsync(editor, versionId, Actions.Publish), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);
        await fixture.WithTestDbAsync(db => db.ContentVersions.Where(v => v.Id == versionId)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.IsMajorChange, true), Ct));
        gate.Release.SetResult();

        (await publish.WaitAsync(GateTimeout, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await OutboxAsync<ContentPublished>()).Should().ContainSingle()
            .Which.IsMajorChange.Should().BeTrue("zdarzenie opisuje wersję, która została opublikowana");
        (await LogsAsync(versionId)).Count(l => l.ToState == VersionState.Published).Should().Be(1);
    }

    // --- granice potoku ---

    [Fact]
    public async Task A_command_that_keeps_losing_is_given_up_after_a_bounded_number_of_attempts_with_409_concurrency_conflict()
    {
        var (_, versionId) = await ApprovedAsync();
        var stale = new StaleSaves();
        await using var host = fixture.WithDbInterceptor(stale);
        using var editor = fixture.CreateClient(TestIdentity.Admin("editor", "redaktor-1"), host);

        var response = await VersionWorkflow.PostAsync(editor, versionId, Actions.Publish);

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "concurrency_conflict");
        stale.Attempts.Should().Be(TransactionBehavior<PublishVersion, Materials.Domain.BuildingBlocks.Result>.MaxAttempts);
        (await StateAsync(versionId)).Should().Be(VersionState.Approved);
        (await OutboxAsync<ContentPublished>()).Should().BeEmpty();
    }

    [Fact]
    public async Task A_deadlock_victim_is_503_retry_later_and_changes_nothing()
    {
        var (_, versionId) = await ApprovedAsync();
        var failing = new FailingCommands(() => SqlExceptionFactory.Create(SqlExceptionFactory.Deadlock),
            sql => sql.Contains("UPDATE", StringComparison.Ordinal));
        await using var host = fixture.WithDbInterceptor(failing);
        using var editor = fixture.CreateClient(TestIdentity.Admin("editor", "redaktor-1"), host);
        failing.Arm();

        var response = await VersionWorkflow.PostAsync(editor, versionId, Actions.Publish);

        await response.ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "retry_later");
        (await StateAsync(versionId)).Should().Be(VersionState.Approved);
        (await OutboxAsync<ContentPublished>()).Should().BeEmpty();
    }
}
