using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Domain.ContentVersions.Events;
using Materials.Catalog.Domain.Markup;
using Materials.Catalog.Domain.Workflow;
using Materials.Catalog.Domain.Workflow.Events;
using static Materials.Tests.Domain.Catalog.CatalogSamples;
using ContentType = Materials.Catalog.Domain.Common.ContentType;
using ReferenceKind = Materials.Catalog.Domain.Common.ReferenceKind;
using ReferenceRole = Materials.Catalog.Domain.Common.ReferenceRole;
using SubjectKind = Materials.Catalog.Domain.Common.SubjectKind;
using VersionState = Materials.Catalog.Domain.Common.VersionState;

namespace Materials.Tests.Domain.Catalog.Contents;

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
    public void A_checking_quiz_blocks_deletion_first_and_lists_quiz_codes_in_order()
    {
        var content = NewContent();

        var result = content.Delete(new ContentUsage([OtherQuiz, Quiz], [Guid.NewGuid()]), T0);

        result.Failure!.Code.Should().Be("quiz_reference_exists");
        result.Failure.Details!["codes"].Should().BeEquivalentTo(
            new[] { ExternalId.Format(OtherQuiz), ExternalId.Format(Quiz) }.Order(StringComparer.Ordinal), o => o.WithStrictOrdering());
        content.IsDeleted.Should().BeFalse();
    }

    [Fact]
    public void A_live_course_blocks_deletion_and_lists_course_ids_in_order()
    {
        var courses = new[] { Guid.NewGuid(), Guid.NewGuid() };

        var result = NewContent().Delete(new ContentUsage([], courses), T0);

        result.Failure!.Code.Should().Be("used_in_course");
        result.Failure.Details!["courseIds"].Should().BeEquivalentTo(courses.Order(), o => o.WithStrictOrdering());
    }

    [Fact]
    public void Deleting_marks_the_content_and_withdrawals_are_logged_and_announced_per_language_in_order()
    {
        var content = NewContent();
        var en = ContentVersionId.New();
        var pl = ContentVersionId.New();

        content.Delete(new ContentUsage([], []), T0.AddHours(1)).IsSuccess.Should().BeTrue();
        content.RecordWithdrawnOnDeletion([new(pl, Pl), new(en, En)], "operator-1", T0.AddHours(1));

        (content.IsDeleted, content.UpdatedAt).Should().Be((true, T0.AddHours(1)));
        content.DomainEvents.Should().BeEquivalentTo(new object[]
        {
            new VersionStateChanged(SubjectKind.Content, en.Value, VersionState.Published, VersionState.Withdrawn, "operator-1", WorkflowComments.Deleted, T0.AddHours(1)),
            new ContentVersionWithdrawn(content.Id, "sen", en, "en", T0.AddHours(1)),
            new VersionStateChanged(SubjectKind.Content, pl.Value, VersionState.Published, VersionState.Withdrawn, "operator-1", WorkflowComments.Deleted, T0.AddHours(1)),
            new ContentVersionWithdrawn(content.Id, "sen", pl, "pl", T0.AddHours(1)),
        }, o => o.WithStrictOrdering().PreferringRuntimeMemberTypes());
    }

    [Fact]
    public void Withdrawals_of_a_content_that_is_not_deleted_are_a_programmer_error()
    {
        var record = () => NewContent().RecordWithdrawnOnDeletion([], "operator-1", T0);

        record.Should().Throw<InvalidOperationException>();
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
        => Content.SlugTaken(SlugOf("sen")).Should().BeEquivalentTo(new { Code = "slug_taken", Message = "Slug 'sen' jest już zajęty." });
}
