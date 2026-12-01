using System.Security.Claims;
using Materials.Catalog.Api.Editorial;
using Materials.Catalog.Domain.Workflow;
using Materials.Shared.Auth;
using Materials.Tests.Integration.Infrastructure;

namespace Materials.Tests.Domain.Catalog.Workflow;

/// <summary>Zakresy tokenu → uprawnienia redakcyjne (mapowanie API) → wykonawca domeny.</summary>
public class EditorialActorTests
{
    private static EditorialActor ActorFor(params string[] scopes)
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(JwtClaims.Scope, string.Join(' ', scopes))], "test"));
        return user.EditorialGrants().ToActor("u");
    }

    /// <summary>Dawne role przełożone na zestawy zakresów dają te same uprawnienia co przedtem role.</summary>
    [Theory]
    [InlineData("author", true, false, false, false)]
    [InlineData("reviewer", false, true, false, false)]
    [InlineData("editor", true, false, true, false)]
    [InlineData("operator", true, true, true, true)]
    [InlineData("reader", false, false, false, false)]
    [InlineData("Operator", false, false, false, false)]
    public void A_former_role_scope_set_grants_exactly_its_permissions(string role, bool write, bool review, bool publish, bool delete)
    {
        var actor = ActorFor(TestIdentity.RoleScopes(role));

        (actor.Has(EditorialPermission.Write), actor.Has(EditorialPermission.Review), actor.Has(EditorialPermission.Publish), actor.Has(EditorialPermission.Delete))
            .Should().Be((write, review, publish, delete));
    }

    [Theory]
    [InlineData(Scopes.ContentWrite, EditorialPermission.Write)]
    [InlineData(Scopes.ContentReview, EditorialPermission.Review)]
    [InlineData(Scopes.ContentPublish, EditorialPermission.Publish)]
    [InlineData(Scopes.ContentDelete, EditorialPermission.Delete)]
    public void Each_workflow_scope_grants_exactly_one_permission(string scope, EditorialPermission permission)
        => ActorFor(scope).Permissions.Should().Equal(permission);

    [Theory]
    [InlineData(Scopes.ContentRead)]
    [InlineData(Scopes.DictionariesWrite)]
    [InlineData(Scopes.SearchReindex)]
    [InlineData(Scopes.CatalogRead)]
    [InlineData("MATERIALS.CONTENT.PUBLISH")]
    [InlineData("materials.content.publish.extra")]
    public void Other_or_inexact_scopes_grant_no_workflow_permission(string scope)
        => ActorFor(scope).Permissions.Should().BeEmpty();

    [Fact]
    public void Scopes_may_come_in_several_claims()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(JwtClaims.Scope, Scopes.ContentRead), new Claim(JwtClaims.Scope, $"{Scopes.ContentPublish}  {Scopes.ContentReview}")], "test"));

        user.EditorialGrants().ToActor("u").Permissions.Should().BeEquivalentTo([EditorialPermission.Review, EditorialPermission.Publish]);
    }
}
