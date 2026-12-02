using Materials.Domain.Contents;
using Materials.Domain.ContentVersions.Events;
using Materials.Domain.Markup;
using Materials.Domain.Workflow;
using Materials.Domain.Workflow.Events;
using static Materials.Domain.Tests.CatalogSamples;
using ContentType = Materials.Domain.Common.ContentType;
using ReferenceKind = Materials.Domain.Common.ReferenceKind;
using ReferenceRole = Materials.Domain.Common.ReferenceRole;
using SubjectKind = Materials.Domain.Common.SubjectKind;
using VersionState = Materials.Domain.Common.VersionState;

namespace Materials.Domain.Tests.Contents;

public class ContentTests
{
    [Fact]
    public void A_new_content_is_alive_and_raises_nothing()
    {
        var content = Content.Create(SlugOf("sen"), ContentType.Audio, T0);

        (content.Slug.Value, content.Type, content.CreatedAt, content.UpdatedAt, content.IsDeleted)
            .Should().Be(("sen", ContentType.Audio, T0, T0, false));
        content.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Deleting_needs_the_delete_permission()
    {
        var content = NewContent();

        content.Delete(new EditorialActor("redaktor", [EditorialPermission.Publish]), new ContentUsage([], []), [], T0)
            .Failure!.Code.Should().Be("forbidden");
        content.IsDeleted.Should().BeFalse();
    }

    [Fact]
    public void A_checking_quiz_blocks_deletion_first_and_lists_quiz_codes_in_order()
    {
        var content = NewContent();

        var result = content.Delete(Operator, new ContentUsage([OtherQuiz, Quiz], [Guid.NewGuid()]), [], T0);

        result.Failure!.Code.Should().Be("quiz_reference_exists");
        result.Failure.Details!["codes"].Should().BeEquivalentTo(
            new[] { ExternalId.Format(OtherQuiz), ExternalId.Format(Quiz) }.Order(StringComparer.Ordinal), o => o.WithStrictOrdering());
        content.IsDeleted.Should().BeFalse();
    }

    [Fact]
    public void A_live_course_blocks_deletion_and_lists_course_ids_in_order()
    {
        var courses = new[] { Guid.NewGuid(), Guid.NewGuid() };

        var result = NewContent().Delete(Operator, new ContentUsage([], courses), [], T0);

        result.Failure!.Code.Should().Be("used_in_course");
        result.Failure.Details!["courseIds"].Should().BeEquivalentTo(courses.Order(), o => o.WithStrictOrdering());
    }

    [Fact]
    public void Deleting_withdraws_published_versions_and_logs_and_announces_them_per_language_in_order()
    {
        var content = NewContent();
        var pl = Draft(content).Revised(content, Publishable(), Processed("Treść.")).MoveTo(content, VersionState.Published);
        var en = Draft(content, En).Revised(content, Publishable(), Processed("Text.")).MoveTo(content, VersionState.Published);

        content.Delete(Operator, new ContentUsage([], []), [pl, en], T0.AddHours(1)).IsSuccess.Should().BeTrue();

        (content.IsDeleted, content.UpdatedAt).Should().Be((true, T0.AddHours(1)));
        (pl.State, en.State).Should().Be((VersionState.Withdrawn, VersionState.Withdrawn));
        content.DomainEvents.Should().BeEquivalentTo(new object[]
        {
            new VersionStateChanged(SubjectKind.Content, en.Id.Value, VersionState.Published, VersionState.Withdrawn, Operator.UserId, WorkflowComments.Deleted, T0.AddHours(1)),
            new ContentVersionWithdrawn(content.Id, SlugOf("sen"), en.Id, Lang("en"), T0.AddHours(1)),
            new VersionStateChanged(SubjectKind.Content, pl.Id.Value, VersionState.Published, VersionState.Withdrawn, Operator.UserId, WorkflowComments.Deleted, T0.AddHours(1)),
            new ContentVersionWithdrawn(content.Id, SlugOf("sen"), pl.Id, Lang("pl"), T0.AddHours(1)),
        }, o => o.WithStrictOrdering().PreferringRuntimeMemberTypes());
        (pl.DomainEvents.Count, en.DomainEvents.Count).Should().Be((0, 0), "dziennik i zdarzenia podnosi materiał, w kolejności języków");
    }

    [Fact]
    public void A_quiz_checks_a_content_only_through_a_checks_reference_outside_withdrawn_versions()
    {
        (ContentUsage.CheckingKind, ContentUsage.CheckingRole, ContentUsage.IgnoredVersionState)
            .Should().Be((ReferenceKind.Quiz, ReferenceRole.Checks, VersionState.Withdrawn));
        ContentUsage.LiveCourseStates.Should().Equal(VersionState.Draft, VersionState.InReview, VersionState.Approved, VersionState.Published);
    }

    [Fact]
    public void A_taken_slug_is_a_conflict()
        => ContentErrors.SlugTaken(SlugOf("sen")).Should().BeEquivalentTo(new { Code = "slug_taken", Message = "Slug 'sen' jest już zajęty." });
}
