using Materials.Application.Features.Contents.CreateContent;
using Materials.Application.Features.ContentVersions.TransitionVersion;
using Materials.Application.Features.Library.Favorites.AddFavorite;
using Materials.Application.Tests.Fakes;
using Materials.Domain.Library;
using Materials.Domain.Library.ClientEvents;

namespace Materials.Application.Tests.Pipeline;

public class PipelineOrderTests
{
    private readonly PipelineHarness _app = new();

    [Fact]
    public async Task Input_refused_by_the_domain_is_a_422_and_nothing_is_saved()
    {
        var result = await _app.SendAsync(new CreateContentCommand("Zły Slug", "article"));

        result.Failure!.Code.Should().Be("validation_failed");
        result.Failure.Errors.Select(e => (e.Field, e.Code)).Should().Equal(("slug", "invalid_value"));
        _app.Contents.Items.Should().BeEmpty();
        _app.UnitOfWork.Log.Should().Equal("begin", "discard", "rollback");
    }

    [Fact]
    public async Task A_valid_command_runs_in_a_transaction_and_is_saved()
    {
        var result = await _app.SendAsync(new CreateContentCommand("sen", "article"));

        result.IsSuccess.Should().BeTrue();
        _app.Contents.Items.Should().ContainSingle(c => c.Id.Value == result.Ok() && c.Slug.Value == "sen");
        _app.UnitOfWork.Log.Should().Equal("begin", "save", "commit");
    }

    [Fact]
    public async Task A_client_event_is_checked_and_recorded_inside_the_transaction_of_its_command()
    {
        var content = Guid.NewGuid();
        _app.Catalog.Version(content);
        var command = new AddFavoriteCommand(Guid.NewGuid(), FakeClock.T0, Exp("mental"), content);

        (await _app.SendAsync(command)).IsSuccess.Should().BeTrue();
        _app.Processed.Items.Should().ContainSingle(p => p.ClientEventId == command.ClientEventId);
        _app.UnitOfWork.Log.Should().Equal("begin", "save", "commit");

        (await _app.SendAsync(command)).Failure.Should().Be(ProcessedClientEventErrors.AlreadyApplied);
        _app.Processed.Items.Should().ContainSingle();
        _app.Favorites.Items.Should().ContainSingle();
        _app.UnitOfWork.Log.Should().Equal("begin", "save", "commit", "begin", "discard", "rollback");
    }

    [Fact]
    public async Task A_refused_client_event_is_not_recorded()
    {
        var command = new AddFavoriteCommand(Guid.NewGuid(), FakeClock.T0, Exp("mental"), Guid.NewGuid());

        (await _app.SendAsync(command)).Failure.Should().Be(LibraryErrors.UnknownContent);

        _app.Processed.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task A_too_long_workflow_comment_is_refused_by_the_version()
    {
        var version = _app.Draft(_app.Content()).In(_app.Contents.Items.Single(), Domain.Common.VersionState.InReview);

        var result = await _app.WithScopes(MaterialsScopes.ContentReview).SendAsync(new TransitionVersionCommand(version.Id.Value, "approved", new string('x', 2001)));

        result.Failure!.Errors.Should().ContainSingle(e => e.Field == "comment" && e.Code == "too_long");
        version.State.Should().Be(Domain.Common.VersionState.InReview);
    }
}
