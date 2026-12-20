using Materials.Domain.BuildingBlocks;
using Materials.Domain.ContentVersions;
using Materials.Domain.ContentVersions.Events;
using Materials.Domain.Contents;
using Materials.Domain.Markup;
using Materials.Domain.Workflow;
using static Materials.Domain.Tests.CatalogSamples;
using EnumText = Materials.Domain.Common.EnumText;
using VersionState = Materials.Domain.Common.VersionState;

namespace Materials.Domain.Tests.Contents;

public class ContentVersionWorkflowTests
{
    public enum Operation
    {
        Submit,
        Approve,
        Reject,
        Recall,
        SendBack,
        Publish,
        Withdraw,
    }

    private static (VersionState From, VersionState To, EditorialPermission Permission) RuleOf(Operation operation) => operation switch
    {
        Operation.Submit => (VersionState.Draft, VersionState.InReview, EditorialPermission.Write),
        Operation.Approve => (VersionState.InReview, VersionState.Approved, EditorialPermission.Review),
        Operation.Reject => (VersionState.InReview, VersionState.Draft, EditorialPermission.Review),
        Operation.Recall => (VersionState.InReview, VersionState.Draft, EditorialPermission.Write),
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
            Operation.Recall => version.RecallFromReview(actor, "uwaga", T0),
            Operation.SendBack => version.SendBackToDraft(actor, "uwaga", T0),
            Operation.Publish => ContentLifecycle.Publish(content, version, null, actor, "uwaga", Processed(version.Body.Markdown), [], T0),
            _ => version.Withdraw(actor, "uwaga", T0),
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

        var logged = version.WorkflowLog.Count;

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
            version.WorkflowLog.Should().HaveCount(logged);
            return;
        }

        result.IsSuccess.Should().BeTrue();
        version.State.Should().Be(to);
        version.WorkflowLog.Should().HaveCount(logged + 1);
        version.WorkflowLog.Last().Should().BeEquivalentTo(new { FromState = (VersionState?)from, ToState = to, UserId = "u", Comment = "uwaga", At = T0 });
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
    public void A_remark_joins_the_talk_about_the_version_and_leaves_its_state_alone()
    {
        var content = NewContent();
        var version = Draft(content).MoveTo(content, VersionState.InReview);
        var reader = new EditorialActor("gość-1", []);

        version.Comment(Operator, "  ", T0).Failure.Should().BeEquivalentTo(new { Code = "validation_failed" });
        version.Comment(reader, "Czy to pewne?", T0).Failure.Should().Be(EditorialVersionErrors.WriteRequired);
        version.Comment(Operator, "  Sprawdź drugi akapit.  ", T0).IsSuccess.Should().BeTrue();

        version.State.Should().Be(VersionState.InReview);
        version.WorkflowLog.Last().Should().BeEquivalentTo(new { FromState = VersionState.InReview, ToState = VersionState.InReview, Comment = "Sprawdź drugi akapit.", UserId = "operator-1" });
    }

    [Fact]
    public void A_publication_is_planned_for_an_approved_version_only_and_the_plan_goes_when_the_version_is_sent_back()
    {
        var content = NewContent();
        var draft = Draft(content);
        var version = Draft(NewContent()).MoveTo(content, VersionState.Approved);
        var author = new EditorialActor("autor-1", [EditorialPermission.Write]);

        draft.SchedulePublication(Operator, T0.AddDays(1), T0).Failure!.Code.Should().Be("invalid_transition");
        version.SchedulePublication(author, T0.AddDays(1), T0).Failure.Should().Be(EditorialVersionErrors.PublishRequired);
        version.SchedulePublication(Operator, null, T0).Failure.Should().Be(EditorialVersionErrors.PublishAtRequired);
        version.SchedulePublication(Operator, T0, T0).Failure.Should().Be(EditorialVersionErrors.PublishAtInPast);
        version.SchedulePublication(Operator, T0.AddDays(1), T0).IsSuccess.Should().BeTrue();
        (version.PublishAt, version.PublishBy).Should().Be((T0.AddDays(1), "operator-1"));

        version.CancelPublication(author).Failure.Should().Be(EditorialVersionErrors.PublishRequired);
        version.CancelPublication(Operator).IsSuccess.Should().BeTrue();
        (version.PublishAt, version.PublishBy).Should().Be((null, null));

        version.SchedulePublication(Operator, T0.AddDays(1), T0).IsSuccess.Should().BeTrue();
        version.GiveUpPublication(EditorialVersionErrors.ExperienceRequired, T0);
        version.PublishAt.Should().BeNull();
        version.WorkflowLog.Last().Should().BeEquivalentTo(new { FromState = VersionState.Approved, ToState = VersionState.Approved, UserId = "operator-1" });
        version.WorkflowLog.Last().Comment.Should().StartWith("Zaplanowana publikacja nie udała się.");

        version.SchedulePublication(Operator, T0.AddDays(1), T0).IsSuccess.Should().BeTrue();
        version.SendBackToDraft(Operator, null, T0).IsSuccess.Should().BeTrue();
        version.PublishAt.Should().BeNull();
    }

    [Fact]
    public void Publication_is_blocked_by_experience_then_completion_then_body_then_broken_references()
    {
        var content = NewContent();
        var bare = Draft(content).MoveTo(content, VersionState.Approved);
        Result Publish(ContentVersion version, MarkupResult body, IReadOnlyList<ValidationError> broken)
            => ContentLifecycle.Publish(content, version, null, Operator, null, body, broken, T0);
        var broken = new[] { ValidationError.ForField("tags[0]", "unknown_tag", "Tag 'sen' nie istnieje w języku 'pl'.") };
        var invalidBody = Invalid(":::nieznany\n:::");

        Publish(bare, invalidBody, broken).Failure!.Code.Should().Be("experience_required");
        var withoutCompletion = Draft(NewContent()).Revised(content, Revision(PublishableInput() with { CompletionPercent = null, CompletionMinSec = null }), Processed("x"))
            .MoveTo(content, VersionState.Approved);
        Publish(withoutCompletion, invalidBody, broken).Failure!.Code.Should().Be("completion_condition_required");
        var complete = Draft(NewContent()).Revised(content, Publishable(), Processed("x")).MoveTo(content, VersionState.Approved);
        Publish(complete, invalidBody, broken).Failure!.Code.Should().Be("invalid_body");
        Publish(complete, Processed("x"), broken).Failure.Should().BeEquivalentTo(new { Code = "broken_reference", Errors = broken });
        complete.State.Should().Be(VersionState.Approved);
    }

    [Fact]
    public void Publishing_supersedes_the_current_publication_of_the_line_and_announces_only_the_new_one()
    {
        var content = NewContent();
        var current = Draft(content).Revised(content, Publishable(), Processed("Stara.")).MoveTo(content, VersionState.Published);
        var next = Draft(content).Revised(content, Publishable(), Processed("Nowa.")).MoveTo(content, VersionState.Approved);

        ContentLifecycle.Publish(content, next, current, Operator, null, Processed("Nowa."), [], T0.AddHours(1)).IsSuccess.Should().BeTrue();

        (current.State, next.State, next.PublishedAt, content.LastPublishedAt).Should().Be(
            (VersionState.Withdrawn, VersionState.Published, T0.AddHours(1), T0.AddHours(1)));
        current.DomainEvents.Should().BeEmpty("wersję zastąpioną ogłasza tylko dziennik");
        current.WorkflowLog.Last().Should().BeEquivalentTo(new
        {
            FromState = (VersionState?)VersionState.Published, ToState = VersionState.Withdrawn, Operator.UserId, Comment = WorkflowComments.Superseded,
            At = T0.AddHours(1),
        });
        next.DomainEvents.OfType<ContentVersionPublished>().Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            ContentId = content.Id, VersionId = next.Id, Language = Lang("pl"), Experiences = new[] { Exp("mental") }, Tags = new[] { Dict("sen") },
            OccurredAt = T0.AddHours(1),
        });
        current.DomainEvents.OfType<ContentVersionWithdrawn>().Should().BeEmpty("materiał jest nadal dostępny w nowej wersji");
    }

    [Fact]
    public void Withdrawing_announces_that_the_content_is_gone_in_the_language()
    {
        var content = NewContent();
        var version = Draft(content).Revised(content, Publishable(), Processed("Treść.")).MoveTo(content, VersionState.Published);

        version.Withdraw(Operator, null, T0).IsSuccess.Should().BeTrue();

        version.DomainEvents.OfType<ContentVersionWithdrawn>().Should().ContainSingle()
            .Which.Should().Be(new ContentVersionWithdrawn(content.Id, version.Id, Lang("pl"), T0));
        version.Withdraw(Operator, null, T0).Failure!.Code.Should().Be("invalid_transition", "wycofanie jest stanem końcowym");
    }
}
