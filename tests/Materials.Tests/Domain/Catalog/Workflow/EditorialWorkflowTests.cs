using Materials.Catalog.Domain.Workflow;
using Materials.Shared.Domain;
using VersionState = Materials.Catalog.Domain.Common.VersionState;

namespace Materials.Tests.Domain.Catalog.Workflow;

/// <summary>
/// Tabela przejść obiegu z pełną macierzą: stan źródłowy × stan docelowy × wykonawca. Dawne role (D5) są przełożone na
/// uprawnienia tak, jak API przekłada ich zestawy zakresów (<see cref="RolePermissions"/>); oczekiwane wyniki na rolę są
/// te same co przed przejściem na zakresy. Dodatkowo każdy podzbiór uprawnień, także taki, którego żadna rola nie dawała.
/// </summary>
public class EditorialWorkflowTests
{
    private const EditorialPermission Write = EditorialPermission.Write;
    private const EditorialPermission Review = EditorialPermission.Review;
    private const EditorialPermission Publish = EditorialPermission.Publish;
    private const EditorialPermission Delete = EditorialPermission.Delete;

    /// <summary>
    /// Rola → uprawnienia (przez zakresy): autor = content.write; recenzent = content.review; redaktor = content.write +
    /// content.publish; operator = content.write + content.review + content.publish + content.delete; czytelnik i brak roli — nic.
    /// </summary>
    public static readonly Dictionary<string, EditorialPermission[]> RolePermissions = new()
    {
        ["author"] = [Write],
        ["reviewer"] = [Review],
        ["editor"] = [Write, Publish],
        ["operator"] = [Write, Review, Publish, Delete],
        ["reader"] = [],
        [""] = [],
    };

    /// <summary>Oczekiwane dozwolone przejścia i role, które mogą je wykonać (spec D5).</summary>
    private static readonly Dictionary<(VersionState From, VersionState To), string[]> Allowed = new()
    {
        [(VersionState.Draft, VersionState.InReview)] = ["author", "editor", "operator"],
        [(VersionState.InReview, VersionState.Approved)] = ["reviewer", "operator"],
        [(VersionState.InReview, VersionState.Draft)] = ["reviewer", "operator"],
        [(VersionState.Approved, VersionState.Published)] = ["editor", "operator"],
        [(VersionState.Approved, VersionState.Draft)] = ["editor", "operator"],
        [(VersionState.Published, VersionState.Withdrawn)] = ["editor", "operator"],
    };

    /// <summary>Uprawnienie wymagane przez każde dozwolone przejście (plan, „Granica BFF ↔ serwis”).</summary>
    private static readonly Dictionary<(VersionState From, VersionState To), EditorialPermission> Required = new()
    {
        [(VersionState.Draft, VersionState.InReview)] = Write,
        [(VersionState.InReview, VersionState.Approved)] = Review,
        [(VersionState.InReview, VersionState.Draft)] = Review,
        [(VersionState.Approved, VersionState.Published)] = Publish,
        [(VersionState.Approved, VersionState.Draft)] = Publish,
        [(VersionState.Published, VersionState.Withdrawn)] = Publish,
    };

    private static EditorialActor Actor(string role) => new("u", RolePermissions[role]);

    public static TheoryData<VersionState, VersionState, string> Matrix()
    {
        var data = new TheoryData<VersionState, VersionState, string>();
        foreach (var from in Enum.GetValues<VersionState>())
        foreach (var to in Enum.GetValues<VersionState>())
        foreach (var role in RolePermissions.Keys)
            data.Add(from, to, role);
        return data;
    }

    [Theory]
    [MemberData(nameof(Matrix))]
    public void Every_state_pair_and_role_is_allowed_only_as_the_transition_table_says(VersionState from, VersionState to, string role)
    {
        var result = EditorialWorkflow.Plan(from, to, Actor(role), "komentarz");

        if (!Allowed.TryGetValue((from, to), out var roles))
        {
            result.Failure!.Code.Should().Be("invalid_transition");
            result.Failure.Kind.Should().Be(FailureKind.Conflict);
        }
        else if (!roles.Contains(role))
        {
            result.Failure!.Kind.Should().Be(FailureKind.Forbidden);
            result.Failure.Message.Should().Contain($"wymaga uprawnienia {EditorialWorkflow.PermissionText(Required[(from, to)])}");
        }
        else
        {
            result.IsSuccess.Should().BeTrue();
            (result.Value.From, result.Value.To).Should().Be((from, to));
        }
    }

    /// <summary>Każdy podzbiór uprawnień dla każdego dozwolonego przejścia — także te, których role nie dawały.</summary>
    public static TheoryData<VersionState, VersionState, EditorialPermission[]> PermissionSubsets()
    {
        EditorialPermission[] all = [Write, Review, Publish, Delete];
        var data = new TheoryData<VersionState, VersionState, EditorialPermission[]>();
        foreach (var (from, to) in Required.Keys)
        for (var mask = 0; mask < 1 << all.Length; mask++)
            data.Add(from, to, [.. all.Where((_, i) => (mask & (1 << i)) != 0)]);
        return data;
    }

    [Theory]
    [MemberData(nameof(PermissionSubsets))]
    public void A_transition_is_allowed_exactly_when_the_actor_has_its_permission(VersionState from, VersionState to, EditorialPermission[] permissions)
    {
        var result = EditorialWorkflow.Plan(from, to, new EditorialActor("u", permissions), "komentarz");

        if (permissions.Contains(Required[(from, to)]))
        {
            result.IsSuccess.Should().BeTrue();
        }
        else
        {
            result.Failure!.Kind.Should().Be(FailureKind.Forbidden);
        }
    }

    /// <summary>Zapis szkicu: dawne role autor, redaktor, operator (uprawnienie write); usunięcie: tylko operator (delete).</summary>
    [Theory]
    [InlineData("author", true, false)]
    [InlineData("reviewer", false, false)]
    [InlineData("editor", true, false)]
    [InlineData("operator", true, true)]
    [InlineData("reader", false, false)]
    [InlineData("", false, false)]
    public void Saving_needs_write_and_deleting_needs_delete_with_the_former_role_outcomes(string role, bool save, bool delete)
    {
        var actor = Actor(role);

        EditorialWorkflow.AuthorizeSave(actor).IsSuccess.Should().Be(save);
        EditorialWorkflow.AuthorizeDeletion(actor).IsSuccess.Should().Be(delete);
        if (!save)
        {
            EditorialWorkflow.AuthorizeSave(actor).Failure!.Kind.Should().Be(FailureKind.Forbidden);
            EditorialWorkflow.AuthorizeSave(actor).Failure!.Code.Should().Be("forbidden");
        }

        if (!delete)
        {
            EditorialWorkflow.AuthorizeDeletion(actor).Failure!.Kind.Should().Be(FailureKind.Forbidden);
        }
    }

    [Fact]
    public void Save_and_delete_depend_only_on_their_own_permission()
    {
        EditorialWorkflow.AuthorizeSave(new EditorialActor("u", [Review, Publish, Delete])).Failure!.Message.Should().Contain("wymaga uprawnienia write");
        EditorialWorkflow.AuthorizeSave(new EditorialActor("u", [Write])).IsSuccess.Should().BeTrue();
        EditorialWorkflow.AuthorizeDeletion(new EditorialActor("u", [Write, Review, Publish])).Failure!.Message.Should().Contain("wymaga uprawnienia delete");
        EditorialWorkflow.AuthorizeDeletion(new EditorialActor("u", [Delete])).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Delete_alone_moves_no_version_through_the_workflow()
    {
        var deleter = new EditorialActor("u", [Delete]);

        foreach (var (from, to) in Required.Keys)
            EditorialWorkflow.Plan(from, to, deleter, "komentarz").Failure!.Kind.Should().Be(FailureKind.Forbidden);
    }

    [Fact]
    public void Publish_without_write_can_publish_withdraw_and_send_back_but_cannot_submit()
    {
        var publisher = new EditorialActor("u", [Publish]);

        EditorialWorkflow.Plan(VersionState.Approved, VersionState.Published, publisher, null).IsSuccess.Should().BeTrue();
        EditorialWorkflow.Plan(VersionState.Approved, VersionState.Draft, publisher, null).IsSuccess.Should().BeTrue();
        EditorialWorkflow.Plan(VersionState.Published, VersionState.Withdrawn, publisher, null).IsSuccess.Should().BeTrue();
        EditorialWorkflow.Plan(VersionState.Draft, VersionState.InReview, publisher, null).Failure!.Kind.Should().Be(FailureKind.Forbidden);
        EditorialWorkflow.Plan(VersionState.InReview, VersionState.Approved, publisher, null).Failure!.Kind.Should().Be(FailureKind.Forbidden);
    }

    [Fact]
    public void Review_and_publish_without_write_take_a_version_from_review_to_publication_but_cannot_submit()
    {
        var actor = new EditorialActor("u", [Review, Publish]);

        EditorialWorkflow.Plan(VersionState.InReview, VersionState.Approved, actor, null).IsSuccess.Should().BeTrue();
        EditorialWorkflow.Plan(VersionState.Approved, VersionState.Published, actor, null).IsSuccess.Should().BeTrue();
        EditorialWorkflow.Plan(VersionState.Draft, VersionState.InReview, actor, null).Failure!.Kind.Should().Be(FailureKind.Forbidden);
    }

    [Fact]
    public void The_table_has_exactly_the_six_transitions_of_the_spec_and_withdrawn_is_final()
    {
        EditorialWorkflow.All.Select(t => (t.From, t.To)).Should().BeEquivalentTo(Allowed.Keys);
        EditorialWorkflow.All.Should().NotContain(t => t.From == VersionState.Withdrawn);
    }

    [Fact]
    public void An_invalid_transition_is_reported_before_the_permission_and_the_comment()
    {
        var result = EditorialWorkflow.Plan(VersionState.Draft, VersionState.Published, Actor("reader"), null);

        result.Failure!.Code.Should().Be("invalid_transition");
        result.Failure.Message.Should().Be("Przejście ze stanu draft do published nie jest dozwolone.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Rejecting_a_version_in_review_requires_a_comment(string? comment)
    {
        var result = EditorialWorkflow.Plan(VersionState.InReview, VersionState.Draft, Actor("reviewer"), comment);

        result.Failure!.Kind.Should().Be(FailureKind.Validation);
        result.Failure.Errors.Should().ContainSingle(e => e.Field == "comment" && e.Code == "required");
    }

    [Fact]
    public void The_permission_is_checked_before_the_missing_comment()
        => EditorialWorkflow.Plan(VersionState.InReview, VersionState.Draft, Actor("author"), null)
            .Failure!.Kind.Should().Be(FailureKind.Forbidden);

    [Fact]
    public void Sending_an_approved_version_back_does_not_require_a_comment()
        => EditorialWorkflow.Plan(VersionState.Approved, VersionState.Draft, Actor("editor"), null).IsSuccess.Should().BeTrue();

    [Fact]
    public void A_comment_is_trimmed_and_limited_to_2000_characters()
    {
        var reviewer = Actor("reviewer");

        EditorialWorkflow.Plan(VersionState.InReview, VersionState.Draft, reviewer, "  popraw wstęp  ").Value.Comment.Should().Be("popraw wstęp");
        EditorialWorkflow.Plan(VersionState.InReview, VersionState.Draft, reviewer, "  " + new string('a', 2000) + "  ").IsSuccess.Should().BeTrue();
        EditorialWorkflow.Plan(VersionState.InReview, VersionState.Draft, reviewer, new string('a', 2001))
            .Failure!.Errors.Should().ContainSingle(e => e.Field == "comment" && e.Code == "too_long");
        EditorialWorkflow.Plan(VersionState.Draft, VersionState.InReview, Actor("author"), "   ").Value.Comment.Should().BeNull();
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
