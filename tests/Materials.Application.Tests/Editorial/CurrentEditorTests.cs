using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Application.Tests.Fakes;
using Materials.Domain.Workflow;

namespace Materials.Application.Tests.Editorial;

public class CurrentEditorTests
{
    private static EditorialActor EditorWith(params string[] scopes)
    {
        var user = new FakeCurrentUser { Subject = "u" };
        user.Scopes.UnionWith(scopes);
        return user.RequireEditor().Ok();
    }

    [Theory]
    [InlineData(MaterialsScopes.ContentWrite, EditorialPermission.Write)]
    [InlineData(MaterialsScopes.ContentReview, EditorialPermission.Review)]
    [InlineData(MaterialsScopes.ContentPublish, EditorialPermission.Publish)]
    [InlineData(MaterialsScopes.ContentDelete, EditorialPermission.Delete)]
    public void Each_workflow_scope_grants_exactly_one_permission(string scope, EditorialPermission permission)
        => EditorWith(scope).Permissions.Should().Equal(permission);

    [Theory]
    [InlineData(MaterialsScopes.ContentRead)]
    [InlineData(MaterialsScopes.DictionariesWrite)]
    [InlineData(MaterialsScopes.SearchReindex)]
    [InlineData(MaterialsScopes.CatalogRead)]
    public void Other_scopes_grant_no_workflow_permission(string scope) => EditorWith(scope).Permissions.Should().BeEmpty();

    [Fact]
    public void The_editor_is_identified_by_the_token_subject() => EditorWith().UserId.Should().Be("u");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void A_token_without_a_subject_gives_no_editor(string? subject)
        => new FakeCurrentUser { Subject = subject }.RequireEditor().Failure.Should().Be(AuthorizationFailures.EditorRequired);
}
