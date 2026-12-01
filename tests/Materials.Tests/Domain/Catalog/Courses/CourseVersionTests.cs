using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Domain.CourseVersions;
using Materials.Catalog.Domain.CourseVersions.Events;
using Materials.Catalog.Domain.Workflow;
using Materials.Catalog.Domain.Workflow.Events;
using static Materials.Tests.Domain.Catalog.CatalogSamples;
using SubjectKind = Materials.Catalog.Domain.Common.SubjectKind;
using VersionState = Materials.Catalog.Domain.Common.VersionState;

namespace Materials.Tests.Domain.Catalog.Courses;

public class CourseVersionTests
{
    private static readonly ContentId A = ContentId.New();
    private static readonly ContentId B = ContentId.New();
    private static readonly ContentId C = ContentId.New();
    private static readonly ContentId D = ContentId.New();

    private static CourseVersion Draft(Course course, CourseVersion? source = null, LanguageCode? language = null)
        => CourseVersion.StartDraft(course.Id, language ?? Pl, VersionNo.First, source, "autor-1", T0);

    private static CourseRevision Plan(params ModulePlan[] modules)
        => new("Kurs", null, null, null, null, null, false, ["mental"], ["sen"], modules);

    private static Dictionary<ContentId, (int Module, LessonId Id, int Order)> Lessons(CourseVersion version)
        => version.Modules.SelectMany(m => m.Lessons.Select(l => (l.ContentId, Value: (m.Order, l.Id, l.Order)))).ToDictionary(x => x.ContentId, x => x.Value);

    [Fact]
    public void A_lesson_that_stays_in_its_module_keeps_its_id_and_a_moved_or_new_lesson_gets_a_new_one()
    {
        var version = Draft(NewCourse());
        version.Revise(Plan(new ModulePlan("M1", [A, B]), new ModulePlan("M2", [C])));
        var before = Lessons(version);
        var moduleIds = version.Modules.OrderBy(m => m.Order).Select(m => m.Id).ToList();

        version.Revise(Plan(new ModulePlan("M1'", [B, A]), new ModulePlan("M2", [D, C])));
        var after = Lessons(version);

        after[A].Should().Be((0, before[A].Id, 1));
        after[B].Should().Be((0, before[B].Id, 0));
        after[C].Should().Be((1, before[C].Id, 1));
        after[D].Module.Should().Be(1);
        after[D].Id.Should().NotBe(before[A].Id).And.NotBe(before[B].Id).And.NotBe(before[C].Id);
        version.Modules.OrderBy(m => m.Order).Select(m => (m.Id, m.Title)).Should().Equal((moduleIds[0], "M1'"), (moduleIds[1], "M2"));

        version.Revise(Plan(new ModulePlan("M1", [C])));
        var moved = Lessons(version);
        moved.Keys.Should().Equal(C);
        moved[C].Id.Should().NotBe(before[C].Id, "lekcja przeniesiona do innego modułu dostaje nowy identyfikator");
        version.Modules.Should().ContainSingle().Which.Id.Should().Be(moduleIds[0]);
    }

    [Fact]
    public void A_copy_keeps_positions_with_new_ids_and_does_not_copy_the_major_change_flag()
    {
        var course = NewCourse();
        var source = Draft(course);
        source.Revise(Plan(new ModulePlan("M1", [A, B]), new ModulePlan("M2", [C])) with { IsMajorChange = true });

        var copy = Draft(course, source, En);

        copy.SourceVersionId.Should().Be(source.Id);
        copy.IsMajorChange.Should().BeFalse();
        copy.Title.Should().Be("Kurs");
        copy.Experiences.Select(e => e.Code).Should().Equal("mental");
        copy.Modules.OrderBy(m => m.Order).Select(m => (m.Order, m.Title, Lessons: string.Join(",", m.Lessons.OrderBy(l => l.Order).Select(l => l.ContentId))))
            .Should().Equal(source.Modules.OrderBy(m => m.Order).Select(m => (m.Order, m.Title, Lessons: string.Join(",", m.Lessons.OrderBy(l => l.Order).Select(l => l.ContentId)))));
        copy.Modules.SelectMany(m => m.Lessons).Select(l => l.Id).Should().NotIntersectWith(source.Modules.SelectMany(m => m.Lessons).Select(l => l.Id));
        copy.Modules.Select(m => m.Id).Should().NotIntersectWith(source.Modules.Select(m => m.Id));
    }

    [Fact]
    public void Publication_requires_experience_then_a_lesson_in_every_module_then_published_lessons()
    {
        var version = Draft(NewCourse());
        CoursePublicationGuards.CheckVersion(version).Failure!.Code.Should().Be("experience_required");

        version.Revise(Plan());
        CoursePublicationGuards.CheckVersion(version).Failure!.Code.Should().Be("lessons_required");

        version.Revise(Plan(new ModulePlan("M1", [A]), new ModulePlan("M2", [])));
        CoursePublicationGuards.CheckVersion(version).Failure!.Code.Should().Be("lessons_required");

        version.Revise(Plan(new ModulePlan("M1", [A, B]), new ModulePlan("M2", [C])));
        CoursePublicationGuards.CheckVersion(version).IsSuccess.Should().BeTrue();
        CoursePublicationGuards.LessonContents(version).Should().BeEquivalentTo([A.Value, B.Value, C.Value]);

        var missing = CoursePublicationGuards.CheckLessonsPublished(version, new HashSet<Guid> { B.Value });
        missing.Failure!.Code.Should().Be("lesson_not_published");
        missing.Failure.Message.Should().Be("Lekcje nie mają opublikowanej wersji w języku 'pl' albo są usunięte.");
        missing.Failure.Details!["contentIds"].Should().BeEquivalentTo(new[] { A.Value, C.Value }.Order(), o => o.WithStrictOrdering());
        CoursePublicationGuards.CheckLessonsPublished(version, new HashSet<Guid> { A.Value, B.Value, C.Value }).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Publishing_and_withdrawing_raise_course_events_with_the_snapshot()
    {
        var course = NewCourse();
        var version = Draft(course);
        version.Revise(Plan(new ModulePlan("M1", [A])) with { Tags = ["sen", "noc"] });
        version.MoveTo(course, VersionState.Approved);
        var previous = CourseVersionId.New();

        version.ApplyTransition(Step(version.PlanTransition(VersionState.Published, Operator, null)), course, [previous], T0);

        version.DomainEvents.Should().BeEquivalentTo(new object[]
        {
            new VersionStateChanged(SubjectKind.Course, previous.Value, VersionState.Published, VersionState.Withdrawn, "operator-1", WorkflowComments.Superseded, T0),
            new VersionStateChanged(SubjectKind.Course, version.Id.Value, VersionState.Approved, VersionState.Published, "operator-1", null, T0),
            new CourseVersionPublished(course.Id, "kurs", version.Id, "pl", ["mental"], ["sen", "noc"], false, T0),
        }, o => o.WithStrictOrdering().PreferringRuntimeMemberTypes());

        version.ClearDomainEvents();
        version.ApplyTransition(Step(version.PlanTransition(VersionState.Withdrawn, Operator, null)), course, [], T0);
        version.DomainEvents.OfType<CourseVersionWithdrawn>().Should().ContainSingle()
            .Which.Should().Be(new CourseVersionWithdrawn(course.Id, "kurs", version.Id, "pl", T0));
    }

    [Fact]
    public void Deleting_a_course_is_never_blocked_and_withdrawals_are_announced_per_language_in_order()
    {
        var course = NewCourse();
        var en = CourseVersionId.New();
        var pl = CourseVersionId.New();

        course.Delete(T0);
        course.RecordWithdrawnOnDeletion([new(pl, Pl), new(en, En)], "operator-1", T0);

        course.IsDeleted.Should().BeTrue();
        course.DomainEvents.OfType<CourseVersionWithdrawn>().Select(e => e.Language).Should().Equal("en", "pl");
        course.DomainEvents.OfType<VersionStateChanged>().Should().OnlyContain(e => e.Comment == WorkflowComments.Deleted && e.Subject == SubjectKind.Course);
    }

    [Fact]
    public void A_draft_course_is_editable_and_logged_as_created()
    {
        var version = Draft(NewCourse());

        version.EnsureEditable().IsSuccess.Should().BeTrue();
        version.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<VersionStateChanged>().Which.Subject.Should().Be(SubjectKind.Course);
        CourseVersion.OpenVersionExists(Pl).Message.Should().Be("Kurs ma już otwartą wersję w języku 'pl'.");
    }
}
