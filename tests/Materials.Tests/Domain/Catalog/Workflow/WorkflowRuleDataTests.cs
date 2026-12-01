using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Workflow;

namespace Materials.Tests.Domain.Catalog.Workflow;

/// <summary>Reguły obiegu, które repozytoria wykonują atomowo w SQL, biorą z domeny jako dane.</summary>
public class WorkflowRuleDataTests
{
    [Fact]
    public void Only_a_draft_is_editable()
        => EditorialWorkflow.EditableState.Should().Be(VersionState.Draft);

    [Fact]
    public void Withdrawal_is_the_published_to_withdrawn_transition_of_the_table()
    {
        EditorialWorkflow.Withdrawal.Should().BeSameAs(EditorialWorkflow.Find(VersionState.Published, VersionState.Withdrawn));
        (EditorialWorkflow.Withdrawal.From, EditorialWorkflow.Withdrawal.To).Should().Be((VersionState.Published, VersionState.Withdrawn));
    }
}
