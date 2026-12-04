using Materials.Application.Features.Contents.CreateContent;
using Materials.Application.Features.Contents.DeleteContent;
using Materials.Application.Tests.Fakes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions.Events;

namespace Materials.Application.Tests.Features.Contents;

public class ContentCommandTests
{
    private readonly PipelineHarness _app = new PipelineHarness().WithScopes(MaterialsScopes.ContentWrite);

    [Fact]
    public async Task Creating_a_content_adds_it_at_the_clock_time()
    {
        var result = await _app.SendAsync(new CreateContentCommand("sen", "audio"));

        _app.Contents.Items.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Id = ContentId.From(result.Ok()), Slug = Slug.Create("sen").Ok(), Type = ContentType.Audio, CreatedAt = FakeClock.T0,
        });
    }

    [Fact]
    public async Task A_taken_slug_is_409_and_adds_nothing()
    {
        _app.Content("sen");

        (await _app.SendAsync(new CreateContentCommand("sen", "article"))).Failure!.Code.Should().Be("slug_taken");
        _app.Contents.Items.Should().ContainSingle();
    }

    [Fact]
    public async Task Deleting_an_unknown_content_is_404()
        => (await _app.SendAsync(new DeleteContentCommand(Guid.NewGuid()))).Failure!.Code.Should().Be("not_found");

    [Fact]
    public async Task Deleting_without_the_delete_scope_is_the_aggregate_refusal_and_changes_nothing()
    {
        var content = _app.Content();

        (await _app.SendAsync(new DeleteContentCommand(content.Id.Value))).Failure!.Code.Should().Be("forbidden");
        content.IsDeleted.Should().BeFalse();
        _app.UnitOfWork.Log.Should().Equal("begin", "discard", "rollback");
    }

    [Fact]
    public async Task Deleting_a_used_content_returns_the_usage_conflict()
    {
        var content = _app.Content();
        _app.Contents.Usage = new ContentUsage([], [Guid.NewGuid()]);
        _app.WithScopes(MaterialsScopes.ContentDelete);

        (await _app.SendAsync(new DeleteContentCommand(content.Id.Value))).Failure!.Code.Should().Be("used_in_course");
    }

    [Fact]
    public async Task Deleting_withdraws_the_published_versions_with_their_events()
    {
        var content = _app.Content();
        var published = _app.Draft(content).In(content, VersionState.Published);
        _app.WithScopes(MaterialsScopes.ContentDelete);

        (await _app.SendAsync(new DeleteContentCommand(content.Id.Value))).IsSuccess.Should().BeTrue();

        (content.IsDeleted, published.State).Should().Be((true, VersionState.Withdrawn));
        published.DomainEvents.OfType<ContentVersionWithdrawn>().Should().ContainSingle();
        _app.UnitOfWork.Log.Should().Equal("begin", "save", "commit");
    }
}
