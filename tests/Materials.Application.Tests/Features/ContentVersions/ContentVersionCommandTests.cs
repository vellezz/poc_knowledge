using Materials.Application.BuildingBlocks;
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

public class ContentVersionCommandTests
{
    private readonly PipelineHarness _app = new();

    private static SaveVersionInput Draft(string title = "Tytuł") => new(
        title, null, null, null, null, null, false, 90, null, null, false, null, "Treść.", ["mental"], [], [], [], [], []);

    [Fact]
    public async Task Creating_a_version_of_an_unknown_content_is_404_and_in_an_unknown_language_422()
    {
        _app.WithScopes(MaterialsScopes.ContentWrite);
        var content = _app.Content();

        (await _app.SendAsync(new CreateVersionCommand(Guid.NewGuid(), LangParam("pl"), null))).Failure!.Code.Should().Be("not_found");
        (await _app.SendAsync(new CreateVersionCommand(content.Id.Value, LangParam("xx"), null))).Failure!.Errors.Should().ContainSingle(e => e.Field == "language");
    }

    [Fact]
    public async Task Creating_a_version_adds_a_draft_numbered_after_the_line()
    {
        _app.WithScopes(MaterialsScopes.ContentWrite);
        var content = _app.Content();
        _app.Draft(content).In(content, VersionState.Published);

        var created = await _app.SendAsync(new CreateVersionCommand(content.Id.Value, LangParam("pl"), null));

        _app.Versions.Items.Should().Contain(v => v.Id.Value == created.Ok().Id && v.VersionNo.Value == 2 && v.State == VersionState.Draft);
    }

    [Fact]
    public async Task Saving_revises_the_draft()
    {
        _app.WithScopes(MaterialsScopes.ContentWrite);
        var content = _app.Content();
        var version = _app.Draft(content, publishable: false);

        (await _app.SendAsync(new SaveVersionCommand(version.Id.Value, version.RowVersion, Draft("Nowy")))).IsSuccess.Should().BeTrue();
        version.Title.Should().Be("Nowy");
        content.UpdatedAt.Should().Be(FakeClock.T0);
    }

    [Fact]
    public async Task Saving_with_a_stale_row_version_conflicts_at_once_and_is_not_run_again()
    {
        _app.WithScopes(MaterialsScopes.ContentWrite);
        var content = _app.Content();
        var version = _app.Draft(content, publishable: false);

        var result = await _app.SendAsync(new SaveVersionCommand(version.Id.Value, version.RowVersion + 1, Draft("Nowy")));

        result.Failure!.Code.Should().Be("concurrency_conflict");
        version.Title.Should().NotBe("Nowy");
        _app.UnitOfWork.Log.Should().Equal("begin", "discard", "rollback");
    }

    [Fact]
    public async Task Saving_an_unknown_version_is_404()
    {
        _app.WithScopes(MaterialsScopes.ContentWrite);

        (await _app.SendAsync(new SaveVersionCommand(Guid.NewGuid(), 1, Draft()))).Failure!.Code.Should().Be("not_found");
    }

    [Fact]
    public async Task An_unknown_version_is_404_for_every_workflow_operation()
    {
        var id = Guid.NewGuid();

        (await _app.SendAsync(new SubmitVersionForReviewCommand(id, null))).Failure!.Code.Should().Be("not_found");
        (await _app.SendAsync(new ApproveVersionCommand(id, null))).Failure!.Code.Should().Be("not_found");
        (await _app.SendAsync(new RejectVersionCommand(id, "x"))).Failure!.Code.Should().Be("not_found");
        (await _app.SendAsync(new SendVersionBackToDraftCommand(id, null))).Failure!.Code.Should().Be("not_found");
        (await _app.SendAsync(new PublishVersionCommand(id, null))).Failure!.Code.Should().Be("not_found");
        (await _app.SendAsync(new WithdrawVersionCommand(id, null))).Failure!.Code.Should().Be("not_found");
    }

    [Fact]
    public async Task Submitting_is_done_by_the_current_user_with_permissions_from_scopes_at_the_clock_time()
    {
        var content = _app.Content();
        var version = _app.Draft(content);
        _app.User.Subject = "autorka";
        _app.WithScopes(MaterialsScopes.ContentWrite);

        (await _app.SendAsync(new SubmitVersionForReviewCommand(version.Id.Value, " Gotowe. "))).IsSuccess.Should().BeTrue();

        version.DomainEvents.Should().ContainSingle().Which.Should().Be(
            new VersionStateChanged(SubjectKind.Content, version.Id.Value, VersionState.Draft, VersionState.InReview, "autorka", "Gotowe.", FakeClock.T0));
        _app.UnitOfWork.Log.Should().Equal("begin", "save", "save", "commit");
    }

    [Fact]
    public async Task A_lost_race_on_the_save_inside_the_handler_is_rerun()
    {
        _app.WithScopes(MaterialsScopes.ContentWrite);
        var content = _app.Content();
        _app.UnitOfWork.SaveFailures.Enqueue(new ConcurrencyConflictException(new InvalidOperationException()));
        _app.UnitOfWork.Discarding.Add(_app.Versions.Items.Clear);

        (await _app.SendAsync(new CreateVersionCommand(content.Id.Value, LangParam("pl"), null))).IsSuccess.Should().BeTrue();

        _app.UnitOfWork.Log.Should().Equal("begin", "save", "rollback", "discard", "begin", "save", "save", "commit");
        _app.Versions.Items.Should().ContainSingle();
    }

    [Fact]
    public async Task A_refusal_of_the_aggregate_is_returned_unchanged_and_rolls_back()
    {
        var version = _app.Draft(_app.Content());

        (await _app.SendAsync(new SubmitVersionForReviewCommand(version.Id.Value, null))).Failure!.Code.Should().Be("forbidden");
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

        (await _app.SendAsync(new ApproveVersionCommand(approved.Id.Value, null))).IsSuccess.Should().BeTrue();
        (await _app.SendAsync(new RejectVersionCommand(rejected.Id.Value, "Popraw."))).IsSuccess.Should().BeTrue();

        (approved.State, rejected.State, rejected.ReviewComment).Should().Be((VersionState.Approved, VersionState.Draft, "Popraw."));
    }

    [Fact]
    public async Task Sending_back_returns_an_approved_version_to_draft()
    {
        _app.WithScopes(MaterialsScopes.ContentPublish);
        var content = _app.Content();
        var version = _app.Draft(content).In(content, VersionState.Approved);

        (await _app.SendAsync(new SendVersionBackToDraftCommand(version.Id.Value, null))).IsSuccess.Should().BeTrue();
        version.State.Should().Be(VersionState.Draft);
    }

    [Fact]
    public async Task Publishing_supersedes_the_current_publication_and_withdrawing_announces_it()
    {
        _app.WithScopes(MaterialsScopes.ContentPublish);
        var content = _app.Content();
        var current = _app.Draft(content).In(content, VersionState.Published);
        var next = _app.Draft(content).In(content, VersionState.Approved);

        (await _app.SendAsync(new PublishVersionCommand(next.Id.Value, null))).IsSuccess.Should().BeTrue();
        (current.State, next.State, content.LastPublishedAt).Should().Be((VersionState.Withdrawn, VersionState.Published, FakeClock.T0));
        next.DomainEvents.OfType<ContentVersionPublished>().Should().ContainSingle();

        (await _app.SendAsync(new WithdrawVersionCommand(next.Id.Value, null))).IsSuccess.Should().BeTrue();
        next.DomainEvents.OfType<ContentVersionWithdrawn>().Should().ContainSingle();
    }
}
