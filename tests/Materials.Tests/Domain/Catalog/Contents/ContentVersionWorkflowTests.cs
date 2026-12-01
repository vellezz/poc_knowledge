using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Domain.ContentVersions.Events;
using Materials.Catalog.Domain.Workflow;
using Materials.Catalog.Domain.Workflow.Events;
using Materials.Shared.Domain;
using static Materials.Tests.Domain.Catalog.CatalogSamples;
using SubjectKind = Materials.Catalog.Domain.Common.SubjectKind;
using VersionState = Materials.Catalog.Domain.Common.VersionState;

namespace Materials.Tests.Domain.Catalog.Contents;

/// <summary>
/// Operacje obiegu wersji materiału nazwane intencją: każda operacja w każdym stanie i z każdym zestawem uprawnień,
/// reguły komentarza, zdarzenia i blokady publikacji — bez bazy.
/// </summary>
public class ContentVersionWorkflowTests
{
    private const EditorialPermission Write = EditorialPermission.Write;
    private const EditorialPermission Review = EditorialPermission.Review;
    private const EditorialPermission Publish = EditorialPermission.Publish;
    private const EditorialPermission Delete = EditorialPermission.Delete;

    public enum Operation
    {
        SubmitForReview,
        Approve,
        Reject,
        SendBackToDraft,
        Publish,
        Withdraw,
    }

    /// <summary>Specyfikacja obiegu: operacja → stan wyjściowy, stan docelowy, wymagane uprawnienie.</summary>
    private static readonly Dictionary<Operation, (VersionState From, VersionState To, EditorialPermission Permission)> Rules = new()
    {
        [Operation.SubmitForReview] = (VersionState.Draft, VersionState.InReview, Write),
        [Operation.Approve] = (VersionState.InReview, VersionState.Approved, Review),
        [Operation.Reject] = (VersionState.InReview, VersionState.Draft, Review),
        [Operation.SendBackToDraft] = (VersionState.Approved, VersionState.Draft, Publish),
        [Operation.Publish] = (VersionState.Approved, VersionState.Published, Publish),
        [Operation.Withdraw] = (VersionState.Published, VersionState.Withdrawn, Publish),
    };

    private static readonly EditorialPermission[] AllPermissions = [Write, Review, Publish, Delete];

    private static (Content Content, ContentVersion Version) VersionIn(VersionState state)
    {
        var content = NewContent();
        var version = Draft(content);
        version.Revise(Publishable(), Processed("Treść."));
        return (content, version.MoveTo(content, state));
    }

    private static Result<Done> Run(Operation operation, ContentVersion version, Content content, EditorialActor actor, string? comment, DateTimeOffset now)
        => operation switch
        {
            Operation.SubmitForReview => version.SubmitForReview(actor, comment, now),
            Operation.Approve => version.Approve(actor, comment, now),
            Operation.Reject => version.Reject(actor, comment, now),
            Operation.SendBackToDraft => version.SendBackToDraft(actor, comment, now),
            Operation.Publish => version.Publish(content, actor, comment, [], now),
            _ => version.Withdraw(content, actor, comment, now),
        };

    public static TheoryData<Operation, VersionState, EditorialPermission[]> Matrix()
    {
        var data = new TheoryData<Operation, VersionState, EditorialPermission[]>();
        foreach (var operation in Enum.GetValues<Operation>())
        foreach (var state in Enum.GetValues<VersionState>())
        for (var mask = 0; mask < 1 << AllPermissions.Length; mask++)
            data.Add(operation, state, [.. AllPermissions.Where((_, i) => (mask & (1 << i)) != 0)]);
        return data;
    }

    [Theory]
    [MemberData(nameof(Matrix))]
    public void Every_operation_in_every_state_with_every_permission_set_follows_the_workflow(
        Operation operation, VersionState state, EditorialPermission[] permissions)
    {
        var (content, version) = VersionIn(state);
        var (from, to, permission) = Rules[operation];
        var at = T0.AddHours(2);

        var result = Run(operation, version, content, new EditorialActor("u-1", permissions), "powód", at);

        if (state != from)
        {
            result.Failure!.Kind.Should().Be(FailureKind.Conflict);
            result.Failure.Code.Should().Be("invalid_transition");
        }
        else if (!permissions.Contains(permission))
        {
            result.Failure!.Kind.Should().Be(FailureKind.Forbidden);
            result.Failure.Code.Should().Be("forbidden");
            result.Failure.Message.Should().Contain($"wymaga uprawnienia {EditorialWorkflow.PermissionText(permission)}");
        }
        else
        {
            result.IsSuccess.Should().BeTrue(result.Failure?.Message);
            version.State.Should().Be(to);
            version.DomainEvents.OfType<VersionStateChanged>().Should().ContainSingle().Which.Should().Be(
                new VersionStateChanged(SubjectKind.Content, version.Id.Value, from, to, "u-1", "powód", at));
            version.DomainEvents.OfType<ContentVersionPublished>().Should().HaveCount(operation == Operation.Publish ? 1 : 0);
            version.DomainEvents.OfType<ContentVersionWithdrawn>().Should().HaveCount(operation == Operation.Withdraw ? 1 : 0);
            return;
        }

        version.State.Should().Be(state, "odmowa niczego nie zmienia");
        version.DomainEvents.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Rejecting_requires_a_comment(string? blank)
    {
        var (_, version) = VersionIn(VersionState.InReview);

        var result = version.Reject(Operator, blank, T0);

        result.Failure!.Kind.Should().Be(FailureKind.Validation);
        result.Failure.Errors.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Code = "required", Field = "comment" });
        version.State.Should().Be(VersionState.InReview);
        version.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void The_permission_is_checked_before_the_required_comment()
    {
        var (_, version) = VersionIn(VersionState.InReview);

        version.Reject(new EditorialActor("autor-1", [Write]), null, T0).Failure!.Kind.Should().Be(FailureKind.Forbidden);
    }

    [Theory]
    [InlineData(Operation.SubmitForReview)]
    [InlineData(Operation.Approve)]
    [InlineData(Operation.SendBackToDraft)]
    [InlineData(Operation.Publish)]
    [InlineData(Operation.Withdraw)]
    public void Other_operations_take_an_optional_comment_that_only_goes_to_the_log(Operation operation)
    {
        foreach (var comment in new[] { null, "  ", " uwaga " })
        {
            var (content, version) = VersionIn(Rules[operation].From);

            Run(operation, version, content, Operator, comment, T0).IsSuccess.Should().BeTrue();

            version.DomainEvents.OfType<VersionStateChanged>().Single().Comment.Should().Be(string.IsNullOrWhiteSpace(comment) ? null : "uwaga");
            version.ReviewComment.Should().BeNull();
        }
    }

    [Theory]
    [MemberData(nameof(Operations))]
    public void A_comment_longer_than_the_limit_is_refused(Operation operation)
    {
        var (content, version) = VersionIn(Rules[operation].From);

        var tooLong = Run(operation, version, content, Operator, new string('a', EditorialWorkflow.MaxCommentLength + 1), T0);
        tooLong.Failure!.Errors.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Code = "too_long", Field = "comment" });
        version.State.Should().Be(Rules[operation].From);

        Run(operation, version, content, Operator, new string('a', EditorialWorkflow.MaxCommentLength), T0).IsSuccess.Should().BeTrue();
    }

    public static TheoryData<Operation> Operations() => [.. Enum.GetValues<Operation>()];

    [Fact]
    public void Rejecting_keeps_the_trimmed_comment_as_the_review_comment_and_submitting_again_clears_it()
    {
        var (_, version) = VersionIn(VersionState.InReview);

        version.Reject(new EditorialActor("recenzent-1", [Review]), " popraw ", T0).IsSuccess.Should().BeTrue();

        (version.State, version.ReviewComment).Should().Be((VersionState.Draft, "popraw"));
        version.DomainEvents.Should().ContainSingle().Which.Should().Be(
            new VersionStateChanged(SubjectKind.Content, version.Id.Value, VersionState.InReview, VersionState.Draft, "recenzent-1", "popraw", T0));

        version.SubmitForReview(Operator, null, T0).IsSuccess.Should().BeTrue();
        version.ReviewComment.Should().BeNull();
    }

    [Fact]
    public void Sending_back_and_approving_leave_the_review_comment_alone()
    {
        var (_, version) = VersionIn(VersionState.InReview);
        version.Reject(Operator, "popraw", T0);
        version.SubmitForReview(Operator, null, T0);
        version.Approve(Operator, "ok", T0);

        version.SendBackToDraft(Operator, "jeszcze poprawka", T0).IsSuccess.Should().BeTrue();

        (version.State, version.ReviewComment).Should().Be((VersionState.Draft, (string?)null));
    }

    [Fact]
    public void Publishing_stamps_the_time_and_raises_the_publication_with_the_facts_of_the_version()
    {
        var content = NewContent();
        var version = Draft(content);
        version.Revise(Publishable() with { Tags = ["sen", "noc"], IsMajorChange = true }, Processed("Treść."));
        version.MoveTo(content, VersionState.Approved);
        var at = T0.AddHours(1);

        version.Publish(content, Operator, null, [], at).IsSuccess.Should().BeTrue();

        (version.State, version.PublishedAt).Should().Be((VersionState.Published, (DateTimeOffset?)at));
        version.DomainEvents.Should().HaveCount(2);
        version.DomainEvents[0].Should().Be(
            new VersionStateChanged(SubjectKind.Content, version.Id.Value, VersionState.Approved, VersionState.Published, "operator-1", null, at));
        version.DomainEvents[1].Should().BeOfType<ContentVersionPublished>().Which.Should().BeEquivalentTo(new
        {
            ContentId = content.Id, Slug = "sen", VersionId = version.Id, Language = "pl",
            Experiences = new[] { "mental" }, Tags = new[] { "sen", "noc" }, IsMajorChange = true, OccurredAt = at,
        });
    }

    private static ContentVersion Approved(Content content, ContentRevision revision)
    {
        var version = Draft(content);
        version.Revise(revision, Processed("Treść."));
        return version.MoveTo(content, VersionState.Approved);
    }

    [Fact]
    public void Publication_guards_refuse_in_order_experience_then_completion_then_broken_references()
    {
        var content = NewContent();
        ValidationError[] broken = [ValidationError.ForField("tags[0]", "unknown_tag", "Tag 'sen' nie istnieje w języku 'pl'.")];

        var nothing = Approved(content, Publishable() with { Experiences = [], Completion = CompletionRule.None });
        nothing.Publish(content, Operator, null, broken, T0).Failure!.Code.Should().Be("experience_required");

        var noCompletion = Approved(content, Publishable() with { Completion = CompletionRule.None });
        noCompletion.Publish(content, Operator, null, broken, T0).Failure!.Code.Should().Be("completion_condition_required");

        var pointing = Approved(content, Publishable());
        var refused = pointing.Publish(content, Operator, null, broken, T0);
        refused.Failure!.Kind.Should().Be(FailureKind.Conflict);
        refused.Failure.Code.Should().Be("broken_reference");
        refused.Failure.Errors.Should().Equal(broken);

        foreach (var version in new[] { nothing, noCompletion, pointing })
        {
            (version.State, version.PublishedAt).Should().Be((VersionState.Approved, (DateTimeOffset?)null));
            version.DomainEvents.Should().BeEmpty();
        }
    }

    [Fact]
    public void State_and_permission_are_checked_before_the_publication_guards()
    {
        var content = NewContent();
        var unpublishable = Draft(content);

        unpublishable.Publish(content, Operator, null, [], T0).Failure!.Code.Should().Be("invalid_transition");

        unpublishable.MoveTo(content, VersionState.Approved);
        unpublishable.Publish(content, new EditorialActor("autor-1", [Write]), null, [], T0).Failure!.Kind.Should().Be(FailureKind.Forbidden);
        unpublishable.Publish(content, Operator, null, [], T0).Failure!.Code.Should().Be("experience_required");
    }

    [Fact]
    public void A_version_of_a_deleted_content_cannot_be_published()
    {
        var (content, version) = VersionIn(VersionState.Approved);
        content.Delete(new ContentUsage([], []), T0).IsSuccess.Should().BeTrue();

        var result = version.Publish(content, Operator, null, [], T0);

        result.Failure!.Kind.Should().Be(FailureKind.NotFound);
        result.Failure.Message.Should().Be($"Wersja {version.Id.Value} nie istnieje.");
        version.State.Should().Be(VersionState.Approved);
        version.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Withdrawing_raises_the_withdrawal_and_keeps_the_publication_time()
    {
        var (content, version) = VersionIn(VersionState.Published);

        version.Withdraw(content, Operator, null, T0.AddDays(1)).IsSuccess.Should().BeTrue();

        (version.State, version.PublishedAt).Should().Be((VersionState.Withdrawn, (DateTimeOffset?)T0));
        version.DomainEvents.OfType<ContentVersionWithdrawn>().Should().ContainSingle()
            .Which.Should().Be(new ContentVersionWithdrawn(content.Id, "sen", version.Id, "pl", T0.AddDays(1)));
    }

    [Fact]
    public void Publishing_or_withdrawing_with_another_content_is_a_programmer_error()
    {
        var (_, approved) = VersionIn(VersionState.Approved);
        var (_, published) = VersionIn(VersionState.Published);
        var other = NewContent("inny");

        ((Action)(() => approved.Publish(other, Operator, null, [], T0))).Should().Throw<ArgumentException>();
        ((Action)(() => published.Withdraw(other, Operator, null, T0))).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void A_newer_publication_supersedes_the_published_version_without_a_withdrawal_event()
    {
        var content = NewContent();
        var previous = Draft(content);
        previous.Revise(Publishable(), Processed("Treść."));
        previous.MoveTo(content, VersionState.Published);
        var successor = Draft(content);
        var at = T0.AddDays(2);

        previous.SupersededBy(successor, new EditorialActor("redaktor-1", [Publish]), at);

        (previous.State, previous.PublishedAt).Should().Be((VersionState.Withdrawn, (DateTimeOffset?)T0));
        previous.DomainEvents.Should().ContainSingle().Which.Should().Be(new VersionStateChanged(
            SubjectKind.Content, previous.Id.Value, VersionState.Published, VersionState.Withdrawn, "redaktor-1", WorkflowComments.Superseded, at));
    }

    [Fact]
    public void Only_a_published_version_is_superseded_and_only_by_another_version_of_its_line()
    {
        var content = NewContent();
        var (_, published) = (content, Draft(content));
        published.Revise(Publishable(), Processed("Treść."));
        published.MoveTo(content, VersionState.Published);
        var approved = Draft(content);
        approved.Revise(Publishable(), Processed("Treść."));
        approved.MoveTo(content, VersionState.Approved);

        ((Action)(() => approved.SupersededBy(published, Operator, T0))).Should().Throw<InvalidOperationException>();
        ((Action)(() => published.SupersededBy(published, Operator, T0))).Should().Throw<ArgumentException>();
        ((Action)(() => published.SupersededBy(Draft(content, En), Operator, T0))).Should().Throw<ArgumentException>();
        ((Action)(() => published.SupersededBy(Draft(NewContent("inny")), Operator, T0))).Should().Throw<ArgumentException>();
        published.State.Should().Be(VersionState.Published);
    }
}
