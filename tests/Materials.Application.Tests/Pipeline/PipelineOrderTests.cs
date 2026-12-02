using Materials.Application.Features.Contents.CreateContent;
using Materials.Application.Features.ContentVersions.ApproveVersion;
using Materials.Application.Tests.Fakes;

namespace Materials.Application.Tests.Pipeline;

public class PipelineOrderTests
{
    private readonly PipelineHarness _app = new();

    [Fact]
    public async Task Invalid_input_is_one_422_with_contract_field_paths_and_opens_no_transaction()
    {
        var result = await _app.SendAsync(new CreateContentCommand("Zły Slug", "wideo"));

        result.Failure!.Code.Should().Be("validation_failed");
        result.Failure.Errors.Select(e => (e.Field, e.Code)).Should().BeEquivalentTo([("slug", "invalid_value"), ("type", "invalid_value")]);
        _app.UnitOfWork.Log.Should().BeEmpty();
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
    public async Task A_too_long_workflow_comment_is_rejected_by_the_validator()
    {
        var result = await _app.SendAsync(new ApproveVersionCommand(Guid.NewGuid(), new string('x', 2001)));

        result.Failure!.Errors.Should().ContainSingle(e => e.Field == "comment" && e.Code == "too_long");
    }
}
