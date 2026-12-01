using Materials.Catalog.Domain.Workflow;
using Materials.Shared.Domain;
using VersionState = Materials.Catalog.Domain.Common.VersionState;

namespace Materials.Tests.Domain.Catalog.Workflow;

/// <summary>Tabela przejść obiegu z pełną macierzą: stan źródłowy × stan docelowy × rola (D5).</summary>
public class EditorialWorkflowTests
{
    private static readonly string[] Roles = [EditorialRoles.Author, EditorialRoles.Reviewer, EditorialRoles.Editor, EditorialRoles.Operator, "reader", ""];

    /// <summary>Oczekiwane dozwolone przejścia i role, które mogą je wykonać (spec D5).</summary>
    private static readonly Dictionary<(VersionState From, VersionState To), string[]> Allowed = new()
    {
        [(VersionState.Draft, VersionState.InReview)] = [EditorialRoles.Author, EditorialRoles.Editor, EditorialRoles.Operator],
        [(VersionState.InReview, VersionState.Approved)] = [EditorialRoles.Reviewer, EditorialRoles.Operator],
        [(VersionState.InReview, VersionState.Draft)] = [EditorialRoles.Reviewer, EditorialRoles.Operator],
        [(VersionState.Approved, VersionState.Published)] = [EditorialRoles.Editor, EditorialRoles.Operator],
        [(VersionState.Approved, VersionState.Draft)] = [EditorialRoles.Editor, EditorialRoles.Operator],
        [(VersionState.Published, VersionState.Withdrawn)] = [EditorialRoles.Editor, EditorialRoles.Operator],
    };

    public static TheoryData<VersionState, VersionState, string> Matrix()
    {
        var data = new TheoryData<VersionState, VersionState, string>();
        foreach (var from in Enum.GetValues<VersionState>())
        foreach (var to in Enum.GetValues<VersionState>())
        foreach (var role in Roles)
            data.Add(from, to, role);
        return data;
    }

    [Theory]
    [MemberData(nameof(Matrix))]
    public void Every_state_pair_and_role_is_allowed_only_as_the_transition_table_says(VersionState from, VersionState to, string role)
    {
        var result = EditorialWorkflow.Plan(from, to, new EditorialActor("u", role), "komentarz");

        if (!Allowed.TryGetValue((from, to), out var roles))
        {
            result.Failure!.Code.Should().Be("invalid_transition");
            result.Failure.Kind.Should().Be(FailureKind.Conflict);
        }
        else if (!roles.Contains(role))
        {
            result.Failure!.Kind.Should().Be(FailureKind.Forbidden);
            result.Failure.Message.Should().Contain($"Rola '{role}'");
        }
        else
        {
            result.IsSuccess.Should().BeTrue();
            (result.Value.From, result.Value.To).Should().Be((from, to));
        }
    }

    [Fact]
    public void The_table_has_exactly_the_six_transitions_of_the_spec_and_withdrawn_is_final()
    {
        EditorialWorkflow.All.Select(t => (t.From, t.To)).Should().BeEquivalentTo(Allowed.Keys);
        EditorialWorkflow.All.Should().NotContain(t => t.From == VersionState.Withdrawn);
    }

    [Fact]
    public void An_invalid_transition_is_reported_before_the_role_and_the_comment()
    {
        var result = EditorialWorkflow.Plan(VersionState.Draft, VersionState.Published, new EditorialActor("u", "reader"), null);

        result.Failure!.Code.Should().Be("invalid_transition");
        result.Failure.Message.Should().Be("Przejście ze stanu draft do published nie jest dozwolone.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Rejecting_a_version_in_review_requires_a_comment(string? comment)
    {
        var result = EditorialWorkflow.Plan(VersionState.InReview, VersionState.Draft, new EditorialActor("u", EditorialRoles.Reviewer), comment);

        result.Failure!.Kind.Should().Be(FailureKind.Validation);
        result.Failure.Errors.Should().ContainSingle(e => e.Field == "comment" && e.Code == "required");
    }

    [Fact]
    public void The_permission_is_checked_before_the_missing_comment()
        => EditorialWorkflow.Plan(VersionState.InReview, VersionState.Draft, new EditorialActor("u", EditorialRoles.Author), null)
            .Failure!.Kind.Should().Be(FailureKind.Forbidden);

    [Fact]
    public void Sending_an_approved_version_back_does_not_require_a_comment()
        => EditorialWorkflow.Plan(VersionState.Approved, VersionState.Draft, new EditorialActor("u", EditorialRoles.Editor), null).IsSuccess.Should().BeTrue();

    [Fact]
    public void A_comment_is_trimmed_and_limited_to_2000_characters()
    {
        var reviewer = new EditorialActor("u", EditorialRoles.Reviewer);

        EditorialWorkflow.Plan(VersionState.InReview, VersionState.Draft, reviewer, "  popraw wstęp  ").Value.Comment.Should().Be("popraw wstęp");
        EditorialWorkflow.Plan(VersionState.InReview, VersionState.Draft, reviewer, "  " + new string('a', 2000) + "  ").IsSuccess.Should().BeTrue();
        EditorialWorkflow.Plan(VersionState.InReview, VersionState.Draft, reviewer, new string('a', 2001))
            .Failure!.Errors.Should().ContainSingle(e => e.Field == "comment" && e.Code == "too_long");
        EditorialWorkflow.Plan(VersionState.Draft, VersionState.InReview, new EditorialActor("u", EditorialRoles.Author), "   ").Value.Comment.Should().BeNull();
    }

    [Theory]
    [InlineData(VersionState.Draft, VersionState.InReview, ReviewCommentChange.Clear, false, false)]
    [InlineData(VersionState.InReview, VersionState.Approved, ReviewCommentChange.Keep, false, false)]
    [InlineData(VersionState.InReview, VersionState.Draft, ReviewCommentChange.Set, false, false)]
    [InlineData(VersionState.Approved, VersionState.Published, ReviewCommentChange.Keep, true, true)]
    [InlineData(VersionState.Approved, VersionState.Draft, ReviewCommentChange.Keep, false, false)]
    [InlineData(VersionState.Published, VersionState.Withdrawn, ReviewCommentChange.Keep, false, false)]
    public void Each_transition_declares_its_effects(VersionState from, VersionState to, ReviewCommentChange comment, bool stampsPublication, bool requiresUnchangedContent)
    {
        var transition = EditorialWorkflow.Find(from, to)!;

        (transition.ReviewComment, transition.StampsPublication, transition.RequiresUnchangedContent)
            .Should().Be((comment, stampsPublication, requiresUnchangedContent));
    }

    [Fact]
    public void Open_states_are_the_ones_before_publication()
        => EditorialWorkflow.OpenStates.Should().Equal(VersionState.Draft, VersionState.InReview, VersionState.Approved);
}
