using Materials.Application.Features.Contents.CreateContent;
using Materials.Application.Features.ContentVersions.ApproveVersion;
using Materials.Application.Tests.Fakes;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Tests.Pipeline;

/// <summary>Kolejność zachowań potoku na prawdziwych komendach: autoryzacja, potem walidacja, a dopiero potem transakcja i handler.</summary>
public class PipelineOrderTests
{
    private readonly PipelineHarness _app = new();

    [Fact]
    public async Task An_anonymous_caller_is_refused_before_anything_else()
    {
        _app.User.IsAuthenticated = false;

        var result = await _app.SendAsync(new CreateContent("zly slug", "nieznany"));

        result.Failure!.Code.Should().Be("forbidden");
        _app.UnitOfWork.Log.Should().BeEmpty();
    }

    [Fact]
    public async Task A_missing_scope_wins_over_invalid_input()
    {
        var result = await _app.SendAsync(new CreateContent("zly slug", "nieznany"));

        result.Failure.Should().BeEquivalentTo(new { Kind = FailureKind.Forbidden, Code = "forbidden" });
        _app.UnitOfWork.Log.Should().BeEmpty();
    }

    [Fact]
    public async Task Invalid_input_is_one_422_with_contract_field_paths_and_opens_no_transaction()
    {
        _app.User.Scopes.Add(MaterialsScopes.ContentWrite);

        var result = await _app.SendAsync(new CreateContent("Zły Slug", "wideo"));

        result.Failure!.Code.Should().Be("validation_failed");
        result.Failure.Errors.Select(e => (e.Field, e.Code)).Should().BeEquivalentTo([("slug", "invalid_value"), ("type", "invalid_value")]);
        _app.UnitOfWork.Log.Should().BeEmpty();
    }

    [Fact]
    public async Task A_valid_command_runs_in_a_transaction_and_is_saved()
    {
        _app.User.Scopes.Add(MaterialsScopes.ContentWrite);

        var result = await _app.SendAsync(new CreateContent("sen", "article"));

        result.IsSuccess.Should().BeTrue();
        _app.Contents.Items.Should().ContainSingle(c => c.Id.Value == result.Value && c.Slug.Value == "sen");
        _app.UnitOfWork.Log.Should().Equal("begin", "save", "commit");
    }

    [Fact]
    public async Task A_too_long_workflow_comment_is_rejected_by_the_validator()
    {
        _app.User.Scopes.Add(MaterialsScopes.ContentRead);

        var result = await _app.SendAsync(new ApproveVersion(Guid.NewGuid(), new string('x', 2001)));

        result.Failure!.Errors.Should().ContainSingle(e => e.Field == "comment" && e.Code == "too_long");
    }
}
