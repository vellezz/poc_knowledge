using Materials.Catalog.Domain.Workflow;

namespace Materials.Tests.Domain.Catalog.Workflow;

public class EditorialActorTests
{
    [Theory]
    [InlineData(EditorialRoles.Author, true, false, false)]
    [InlineData(EditorialRoles.Reviewer, false, true, false)]
    [InlineData(EditorialRoles.Editor, true, false, true)]
    [InlineData(EditorialRoles.Operator, true, true, true)]
    [InlineData("reader", false, false, false)]
    [InlineData("Operator", false, false, false)]
    public void A_role_grants_exactly_its_permissions(string role, bool submit, bool review, bool publish)
    {
        var actor = new EditorialActor("u", role);

        (actor.Has(EditorialPermission.Submit), actor.Has(EditorialPermission.Review), actor.Has(EditorialPermission.Publish))
            .Should().Be((submit, review, publish));
    }
}
