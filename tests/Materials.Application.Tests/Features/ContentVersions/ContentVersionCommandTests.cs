using Materials.Application.Features.ContentVersions.ApproveVersion;
using Materials.Application.Features.ContentVersions.CreateVersion;
using Materials.Application.Features.ContentVersions.PublishVersion;
using Materials.Application.Features.ContentVersions.RejectVersion;
using Materials.Application.Features.ContentVersions.SaveVersion;
using Materials.Application.Features.ContentVersions.SendVersionBackToDraft;
using Materials.Application.Features.ContentVersions.SubmitVersionForReview;
using Materials.Application.Features.ContentVersions.WithdrawVersion;
using Materials.Application.Tests.Fakes;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions.Events;
using Materials.Domain.Workflow.Events;

namespace Materials.Application.Tests.Features.ContentVersions;

/// <summary>
/// Handlery przypadków użycia wersji materiału: wczytują wersję (i materiał), wołają jedną metodę agregatu z wykonawcą
/// zbudowanym z bieżącego użytkownika i czasem z zegara, a zapis zostawiają potokowi.
/// </summary>
public class ContentVersionCommandTests
{
    private readonly PipelineHarness _app = new PipelineHarness().WithScopes(MaterialsScopes.ContentRead);

    private static SaveVersionCommand Draft(string title = "Tytuł") => new(
        title, null, null, null, null, null, false, 90, null, null, false, null, "Treść.", ["mental"], [], [], [], [], []);

    [Fact]
    public async Task Creating_a_version_of_an_unknown_content_is_404_and_in_an_unknown_language_422()
    {
        _app.WithScopes(MaterialsScopes.ContentWrite);
        var content = _app.Content();

        (await _app.SendAsync(new CreateVersion(Guid.NewGuid(), LangParam("pl"), null))).Failure!.Code.Should().Be("not_found");
        (await _app.SendAsync(new CreateVersion(content.Id.Value, LangParam("xx"), null))).Failure!.Errors.Should().ContainSingle(e => e.Field == "language");
    }

    [Fact]
    public async Task Creating_a_version_adds_a_draft_numbered_after_the_line()
    {
        _app.WithScopes(MaterialsScopes.ContentWrite);
        var content = _app.Content();
        _app.Draft(content).In(content, VersionState.Published);

        var created = await _app.SendAsync(new CreateVersion(content.Id.Value, LangParam("pl"), null));

        _app.Versions.Items.Should().Contain(v => v.Id.Value == created.Value && v.VersionNo.Value == 2 && v.State == VersionState.Draft);
    }

    [Fact]
    public async Task Saving_revises_the_draft_and_a_stale_if_match_is_409()
    {
        _app.WithScopes(MaterialsScopes.ContentWrite);
        var content = _app.Content();
        var version = _app.Draft(content, publishable: false);

        (await _app.SendAsync(new SaveVersion(version.Id.Value, [9, 9], Draft()))).Failure!.Code.Should().Be("concurrency_conflict");
        (await _app.SendAsync(new SaveVersion(version.Id.Value, version.RowVersion, Draft("Nowy")))).IsSuccess.Should().BeTrue();
        version.Title.Should().Be("Nowy");
        content.UpdatedAt.Should().Be(FakeClock.T0);
    }

    [Fact]
    public async Task Saving_an_unknown_version_is_404()
    {
        _app.WithScopes(MaterialsScopes.ContentWrite);

        (await _app.SendAsync(new SaveVersion(Guid.NewGuid(), [1], Draft()))).Failure!.Code.Should().Be("not_found");
    }

    [Fact]
    public async Task An_unknown_version_is_404_for_every_workflow_operation()
    {
        var id = Guid.NewGuid();

        (await _app.SendAsync(new SubmitVersionForReview(id, null))).Failure!.Code.Should().Be("not_found");
        (await _app.SendAsync(new ApproveVersion(id, null))).Failure!.Code.Should().Be("not_found");
        (await _app.SendAsync(new RejectVersion(id, "x"))).Failure!.Code.Should().Be("not_found");
        (await _app.SendAsync(new SendVersionBackToDraft(id, null))).Failure!.Code.Should().Be("not_found");
        (await _app.SendAsync(new PublishVersion(id, null))).Failure!.Code.Should().Be("not_found");
        (await _app.SendAsync(new WithdrawVersion(id, null))).Failure!.Code.Should().Be("not_found");
    }

    [Fact]
    public async Task Submitting_is_done_by_the_current_user_with_permissions_from_scopes_at_the_clock_time()
    {
        var content = _app.Content();
        var version = _app.Draft(content);
        _app.User.Subject = "autorka";
        _app.WithScopes(MaterialsScopes.ContentWrite);

        (await _app.SendAsync(new SubmitVersionForReview(version.Id.Value, " Gotowe. "))).IsSuccess.Should().BeTrue();

        version.DomainEvents.Should().ContainSingle().Which.Should().Be(
            new VersionStateChanged(SubjectKind.Content, version.Id.Value, VersionState.Draft, VersionState.InReview, "autorka", "Gotowe.", FakeClock.T0));
        _app.UnitOfWork.Log.Should().Equal("begin", "save", "commit");
    }

    [Fact]
    public async Task A_refusal_of_the_aggregate_is_returned_unchanged_and_rolls_back()
    {
        var version = _app.Draft(_app.Content());

        (await _app.SendAsync(new SubmitVersionForReview(version.Id.Value, null))).Failure!.Code.Should().Be("forbidden");
        version.State.Should().Be(VersionState.Draft);
        _app.UnitOfWork.Log.Should().Equal("begin", "discard", "rollback");
    }

    [Fact]
    public async Task Reviewing_approves_or_rejects_with_a_review_comment()
    {
        _app.WithScopes(MaterialsScopes.ContentReview);
        var content = _app.Content();
        var approved = _app.Draft(content).In(content, VersionState.InReview);
        var rejected = _app.Draft(_app.Content("drugi")).In(content, VersionState.InReview);

        (await _app.SendAsync(new ApproveVersion(approved.Id.Value, null))).IsSuccess.Should().BeTrue();
        (await _app.SendAsync(new RejectVersion(rejected.Id.Value, "Popraw."))).IsSuccess.Should().BeTrue();

        (approved.State, rejected.State, rejected.ReviewComment).Should().Be((VersionState.Approved, VersionState.Draft, "Popraw."));
    }

    [Fact]
    public async Task Sending_back_returns_an_approved_version_to_draft()
    {
        _app.WithScopes(MaterialsScopes.ContentPublish);
        var content = _app.Content();
        var version = _app.Draft(content).In(content, VersionState.Approved);

        (await _app.SendAsync(new SendVersionBackToDraft(version.Id.Value, null))).IsSuccess.Should().BeTrue();
        version.State.Should().Be(VersionState.Draft);
    }

    [Fact]
    public async Task Publishing_supersedes_the_current_publication_and_withdrawing_announces_it()
    {
        _app.WithScopes(MaterialsScopes.ContentPublish);
        var content = _app.Content();
        var current = _app.Draft(content).In(content, VersionState.Published);
        var next = _app.Draft(content).In(content, VersionState.Approved);

        (await _app.SendAsync(new PublishVersion(next.Id.Value, null))).IsSuccess.Should().BeTrue();
        (current.State, next.State, content.LastPublishedAt).Should().Be((VersionState.Withdrawn, VersionState.Published, FakeClock.T0));
        next.DomainEvents.OfType<ContentVersionPublished>().Should().ContainSingle();

        (await _app.SendAsync(new WithdrawVersion(next.Id.Value, null))).IsSuccess.Should().BeTrue();
        next.DomainEvents.OfType<ContentVersionWithdrawn>().Should().ContainSingle();
    }
}
