using Materials.Domain.BuildingBlocks;
using Materials.Domain.ContentVersions;
using Materials.Domain.ContentVersions.Events;
using Materials.Domain.Markup;
using Materials.Domain.Workflow;
using Materials.Domain.Workflow.Events;
using static Materials.Domain.Tests.CatalogSamples;
using EnumText = Materials.Domain.Common.EnumText;
using SubjectKind = Materials.Domain.Common.SubjectKind;
using VersionState = Materials.Domain.Common.VersionState;

namespace Materials.Domain.Tests.Contents;

/// <summary>
/// Operacje obiegu wersji materiału jako niezmienniki: każda operacja ma jeden stan wyjściowy i jedno wymagane uprawnienie;
/// w innym stanie to <c>invalid_transition</c> (przed sprawdzeniem uprawnienia), bez uprawnienia — <c>forbidden</c>, a
/// odmowa niczego nie zmienia i nie podnosi zdarzeń. Udana operacja zmienia stan dokładnie raz i podnosi jeden wpis dziennika.
/// </summary>
public class ContentVersionWorkflowTests
{
    public enum Operation
    {
        Submit,
        Approve,
        Reject,
        SendBack,
        Publish,
        Withdraw,
    }

    private static (VersionState From, VersionState To, EditorialPermission Permission) RuleOf(Operation operation) => operation switch
    {
        Operation.Submit => (VersionState.Draft, VersionState.InReview, EditorialPermission.Write),
        Operation.Approve => (VersionState.InReview, VersionState.Approved, EditorialPermission.Review),
        Operation.Reject => (VersionState.InReview, VersionState.Draft, EditorialPermission.Review),
        Operation.SendBack => (VersionState.Approved, VersionState.Draft, EditorialPermission.Publish),
        Operation.Publish => (VersionState.Approved, VersionState.Published, EditorialPermission.Publish),
        _ => (VersionState.Published, VersionState.Withdrawn, EditorialPermission.Publish),
    };

    private static Result Perform(Operation operation, ContentVersion version, Materials.Domain.Contents.Content content, EditorialActor actor)
        => operation switch
        {
            Operation.Submit => version.SubmitForReview(actor, "uwaga", T0),
            Operation.Approve => version.Approve(actor, "uwaga", T0),
            Operation.Reject => version.Reject(actor, "uwaga", T0),
            Operation.SendBack => version.SendBackToDraft(actor, "uwaga", T0),
            Operation.Publish => version.Publish(content, null, actor, "uwaga", Processed(version.Body.Markdown), [], T0),
            _ => version.Withdraw(content, actor, "uwaga", T0),
        };

    public static TheoryData<Operation, VersionState, bool> Cases()
    {
        var data = new TheoryData<Operation, VersionState, bool>();
        foreach (var operation in Enum.GetValues<Operation>())
        foreach (var state in Enum.GetValues<VersionState>())
        foreach (var permitted in new[] { true, false })
        {
            data.Add(operation, state, permitted);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void An_operation_is_allowed_only_from_its_state_and_only_with_its_permission(Operation operation, VersionState state, bool permitted)
    {
        var content = NewContent();
        var version = Draft(content).Revised(content, Publishable(), Processed("Treść.")).MoveTo(content, state);
        var (from, to, permission) = RuleOf(operation);
        var actor = new EditorialActor("u", permitted ? [permission] : Enum.GetValues<EditorialPermission>().Where(p => p != permission));

        var result = Perform(operation, version, content, actor);

        if (state != from)
        {
            result.Failure!.Code.Should().Be("invalid_transition");
            result.Failure.Message.Should().Be($"Przejście ze stanu {EnumText.ToText(state)} do {EnumText.ToText(to)} nie jest dozwolone.");
        }
        else if (!permitted)
        {
            result.Failure!.Code.Should().Be("forbidden");
        }

        if (state != from || !permitted)
        {
            version.State.Should().Be(state);
            version.DomainEvents.Should().BeEmpty();
            return;
        }

        result.IsSuccess.Should().BeTrue();
        version.State.Should().Be(to);
        version.DomainEvents.OfType<VersionStateChanged>().Should().ContainSingle()
            .Which.Should().Be(new VersionStateChanged(SubjectKind.Content, version.Id.Value, from, to, "u", "uwaga", T0));
    }

    [Fact]
    public void Rejecting_requires_a_comment_which_becomes_the_review_comment_until_the_next_submission()
    {
        var content = NewContent();
        var version = Draft(content).MoveTo(content, VersionState.InReview);

        version.Reject(Operator, "  ", T0).Failure.Should().BeEquivalentTo(new { Code = "validation_failed" });
        version.Reject(Operator, "  Popraw wstęp.  ", T0).IsSuccess.Should().BeTrue();
        version.ReviewComment.Should().Be("Popraw wstęp.");

        version.SubmitForReview(Operator, null, T0).IsSuccess.Should().BeTrue();
        version.ReviewComment.Should().BeNull();
    }

    [Fact]
    public void Publication_is_blocked_by_experience_then_completion_then_body_then_broken_references()
    {
        var content = NewContent();
        var bare = Draft(content).MoveTo(content, VersionState.Approved);
        Result Publish(ContentVersion version, MarkupResult body, IReadOnlyList<ValidationError> broken)
            => version.Publish(content, null, Operator, null, body, broken, T0);
        var broken = new[] { ValidationError.ForField("tags[0]", "unknown_tag", "Tag 'sen' nie istnieje w języku 'pl'.") };
        var invalidBody = Invalid(":::nieznany\n:::");

        Publish(bare, invalidBody, broken).Failure!.Code.Should().Be("experience_required");
        var withoutCompletion = Draft(NewContent("b")).Revised(content, Publishable() with { Completion = CompletionRule.None }, Processed("x"))
            .MoveTo(content, VersionState.Approved);
        Publish(withoutCompletion, invalidBody, broken).Failure!.Code.Should().Be("completion_condition_required");
        var complete = Draft(NewContent("c")).Revised(content, Publishable(), Processed("x")).MoveTo(content, VersionState.Approved);
        Publish(complete, invalidBody, broken).Failure!.Code.Should().Be("invalid_body");
        Publish(complete, Processed("x"), broken).Failure.Should().BeEquivalentTo(new { Code = "broken_reference", Errors = broken });
        complete.State.Should().Be(VersionState.Approved);
    }

    [Fact]
    public void Publishing_supersedes_the_current_publication_of_the_line_and_announces_only_the_new_one()
    {
        var content = NewContent();
        var current = Draft(content).Revised(content, Publishable(), Processed("Stara.")).MoveTo(content, VersionState.Published);
        var next = Draft(content).Revised(content, Publishable() with { IsMajorChange = true }, Processed("Nowa.")).MoveTo(content, VersionState.Approved);

        next.Publish(content, current, Operator, null, Processed("Nowa."), [], T0.AddHours(1)).IsSuccess.Should().BeTrue();

        (current.State, next.State, next.PublishedAt, content.LastPublishedAt).Should().Be(
            (VersionState.Withdrawn, VersionState.Published, T0.AddHours(1), T0.AddHours(1)));
        current.DomainEvents.Should().ContainSingle().Which.Should().Be(new VersionStateChanged(
            SubjectKind.Content, current.Id.Value, VersionState.Published, VersionState.Withdrawn, Operator.UserId, WorkflowComments.Superseded, T0.AddHours(1)));
        next.DomainEvents.OfType<ContentVersionPublished>().Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            ContentId = content.Id, Slug = SlugOf("sen"), VersionId = next.Id, Language = Lang("pl"), Experiences = new[] { Exp("mental") }, Tags = new[] { "sen" }, IsMajorChange = true,
            OccurredAt = T0.AddHours(1),
        });
        current.DomainEvents.OfType<ContentVersionWithdrawn>().Should().BeEmpty("materiał jest nadal dostępny w nowej wersji");
    }

    [Fact]
    public void Withdrawing_announces_that_the_content_is_gone_in_the_language()
    {
        var content = NewContent();
        var version = Draft(content).Revised(content, Publishable(), Processed("Treść.")).MoveTo(content, VersionState.Published);

        version.Withdraw(content, Operator, null, T0).IsSuccess.Should().BeTrue();

        version.DomainEvents.OfType<ContentVersionWithdrawn>().Should().ContainSingle()
            .Which.Should().Be(new ContentVersionWithdrawn(content.Id, SlugOf("sen"), version.Id, Lang("pl"), T0));
        version.Withdraw(content, Operator, null, T0).Failure!.Code.Should().Be("invalid_transition", "wycofanie jest stanem końcowym");
    }
}
