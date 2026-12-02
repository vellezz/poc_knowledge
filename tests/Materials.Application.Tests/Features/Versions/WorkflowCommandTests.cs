using Materials.Application.Features.Versions;
using Materials.Application.Tests.Fakes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.ContentVersions.Events;
using Materials.Domain.Workflow;
using Materials.Domain.Workflow.Events;

namespace Materials.Application.Tests.Features.Versions;

/// <summary>
/// Handlery operacji obiegu wersji materiału: wczytują wersję (i materiał), wołają jedną metodę agregatu z wykonawcą
/// zbudowanym z bieżącego użytkownika i czasem z zegara, a zapis zostawiają potokowi.
/// </summary>
public class WorkflowCommandTests
{
    private readonly PipelineHarness _app = new();
    private readonly Content _content = Content.Create(Slug.FromTrusted("sen"), ContentType.Article, FakeClock.T0);

    public WorkflowCommandTests()
    {
        _app.Contents.Add(_content);
        _app.User.Scopes.Add(MaterialsScopes.ContentRead);
    }

    private ContentVersion DraftInLine()
    {
        var operatorActor = new EditorialActor("autor", [EditorialPermission.Write]);
        var started = _content.StartVersion(LanguageCode.FromTrusted("pl"), new VersionLine(null, false), null, new FakeMarkupProcessor().Process(""), operatorActor, FakeClock.T0);
        started.TryGetValue(out var version, out _).Should().BeTrue();
        _app.Versions.Add(version!);
        version!.ClearDomainEvents();
        return version;
    }

    [Fact]
    public async Task An_unknown_version_is_404_and_nothing_is_saved()
    {
        var result = await _app.SendAsync(new SubmitVersionForReview(Guid.NewGuid(), null));

        result.Failure!.Code.Should().Be("not_found");
        _app.UnitOfWork.Log.Should().NotContain("save");
    }

    [Fact]
    public async Task The_operation_is_performed_by_the_current_user_with_permissions_from_scopes_at_the_clock_time()
    {
        var version = DraftInLine();
        _app.User.Subject = "autorka";
        _app.User.Scopes.Add(MaterialsScopes.ContentWrite);

        var result = await _app.SendAsync(new SubmitVersionForReview(version.Id.Value, " Gotowe. "));

        result.IsSuccess.Should().BeTrue();
        version.State.Should().Be(VersionState.InReview);
        version.DomainEvents.Should().ContainSingle().Which.Should().Be(
            new VersionStateChanged(SubjectKind.Content, version.Id.Value, VersionState.Draft, VersionState.InReview, "autorka", "Gotowe.", FakeClock.T0));
        _app.UnitOfWork.Log.Should().Equal("begin", "save", "commit");
    }

    [Fact]
    public async Task A_refusal_of_the_aggregate_is_returned_and_rolls_back()
    {
        var version = DraftInLine();

        var result = await _app.SendAsync(new SubmitVersionForReview(version.Id.Value, null));

        result.Failure!.Code.Should().Be("forbidden", "token ma tylko materials.content.read");
        version.State.Should().Be(VersionState.Draft);
        _app.UnitOfWork.Log.Should().Equal("begin", "discard", "rollback");
    }

    [Fact]
    public async Task Publishing_loads_the_content_and_the_current_publication_and_supersedes_it()
    {
        _app.User.Scopes.UnionWith([MaterialsScopes.ContentWrite, MaterialsScopes.ContentReview, MaterialsScopes.ContentPublish]);
        var current = await PublishedAsync();
        var next = Publishable(DraftInLine());
        await _app.SendAsync(new SubmitVersionForReview(next.Id.Value, null));
        await _app.SendAsync(new ApproveVersion(next.Id.Value, null));

        var result = await _app.SendAsync(new PublishVersion(next.Id.Value, null));

        result.Failure.Should().BeNull();
        (current.State, next.State).Should().Be((VersionState.Withdrawn, VersionState.Published));
        next.DomainEvents.OfType<ContentVersionPublished>().Should().ContainSingle();
        _content.LastPublishedAt.Should().Be(FakeClock.T0);
    }

    [Fact]
    public async Task Deleting_a_content_withdraws_its_publication()
    {
        _app.User.Scopes.UnionWith([MaterialsScopes.ContentWrite, MaterialsScopes.ContentReview, MaterialsScopes.ContentPublish, MaterialsScopes.ContentDelete]);
        var published = await PublishedAsync();

        var result = await _app.SendAsync(new Application.Features.Contents.DeleteContent(_content.Id.Value));

        result.IsSuccess.Should().BeTrue();
        (_content.IsDeleted, published.State).Should().Be((true, VersionState.Withdrawn));
        _content.DomainEvents.OfType<ContentVersionWithdrawn>().Should().ContainSingle();
    }

    /// <summary>Szkic z experience i progiem ukończenia (spełnia blokady publikacji).</summary>
    private ContentVersion Publishable(ContentVersion version)
    {
        var editor = new EditorialActor("redaktor", Enum.GetValues<EditorialPermission>());
        var revision = ContentRevision.Empty with { Title = "T", Experiences = ["mental"], Completion = CompletionRuleOf(90) };
        version.Revise(_content, editor, version.RowVersion, revision, new FakeMarkupProcessor().Process("x"), [], FakeClock.T0).IsSuccess.Should().BeTrue();
        return version;
    }

    private async Task<ContentVersion> PublishedAsync()
    {
        var version = Publishable(DraftInLine());
        await _app.SendAsync(new SubmitVersionForReview(version.Id.Value, null));
        await _app.SendAsync(new ApproveVersion(version.Id.Value, null));
        (await _app.SendAsync(new PublishVersion(version.Id.Value, null))).Failure.Should().BeNull();
        version.ClearDomainEvents();
        return version;
    }

    private static CompletionRule CompletionRuleOf(int percent)
    {
        CompletionRule.Create(percent, null).TryGetValue(out var rule, out _).Should().BeTrue();
        return rule!;
    }
}
