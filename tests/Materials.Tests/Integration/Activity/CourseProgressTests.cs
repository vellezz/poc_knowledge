using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.Tests.Integration.Activity.ActivityApi;
using static Materials.Tests.Integration.Activity.LibraryApi;

namespace Materials.Tests.Integration.Activity;

/// <summary>
/// Zapis na kurs (<c>course_enrolled</c>), ostatnia lekcja (<c>lesson_opened</c>) i ukończenie kursu po ukończeniu
/// wszystkich lekcji wersji, na którą użytkownik jest zapisany. <c>CourseEnrolled</c> i <c>CourseCompleted</c> raz.
/// </summary>
[Collection("app")]
public class CourseProgressTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _user = fixture.User("user-1");
    private SeededContent _first = null!;
    private SeededContent _second = null!;
    private SeededCourse _course = null!;

    public async ValueTask InitializeAsync()
    {
        await fixture.ResetAsync();
        _first = await SeedContentAsync(fixture, "lekcja-1");
        _second = await SeedContentAsync(fixture, "lekcja-2");
        _course = await SeedCourseAsync(fixture, "kurs", [_first.ContentId, _second.ContentId]);
    }

    public ValueTask DisposeAsync()
    {
        _user.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Enrolling_creates_the_enrollment_and_writes_CourseEnrolled_once()
    {
        var enroll = Enroll(_course, T0);

        (await _user.PostAsync(enroll)).Should().Equal(EventResult.Applied(enroll.ClientEventId!.Value));

        var enrollment = await EnrollmentAsync(fixture, "user-1", _course.CourseId);
        enrollment.Should().NotBeNull();
        enrollment!.CourseVersionId.Should().Be(_course.CourseVersionId);
        enrollment.EnrolledAt.Should().Be(T0);
        enrollment.CompletedAt.Should().BeNull();
        enrollment.LastLessonId.Should().BeNull();
        var enrolled = (await OutboxAsync(fixture, "CourseEnrolled")).Single();
        enrolled.GetProperty("userId").GetString().Should().Be("user-1");
        enrolled.GetProperty("courseId").GetGuid().Should().Be(_course.CourseId);
        enrolled.GetProperty("courseVersionId").GetGuid().Should().Be(_course.CourseVersionId);
        enrolled.GetProperty("language").GetString().Should().Be("pl");
        enrolled.GetProperty("occurredAt").GetDateTimeOffset().Should().Be(T0);

        (await _user.PostAsync(enroll)).Single().Status.Should().Be("duplicate", "zastosowane zdarzenie kursu jest zapisane");
        (await _user.PostAsync(Enroll(_course, T0.AddDays(1)))).Single().Status.Should().Be("applied");

        (await OutboxAsync(fixture, "CourseEnrolled")).Should().ContainSingle("powtórny zapis nie dubluje");
        (await fixture.WithActivityAsync(db => db.Enrollments.CountAsync(Ct))).Should().Be(1);
        (await EnrollmentAsync(fixture, "user-1", _course.CourseId))!.EnrolledAt.Should().Be(T0);
    }

    [Fact]
    public async Task Re_enrolling_with_a_newer_version_moves_the_enrollment_to_it_and_keeps_EnrolledAt()
    {
        await _user.PostAsync(Enroll(_course, T0));
        await SetCourseVersionStateAsync(fixture, _course.CourseVersionId, VersionState.Withdrawn);
        var third = await SeedContentAsync(fixture, "lekcja-3");
        var v2 = await AddCourseVersionAsync(fixture, _course.CourseId, 2, [_first.ContentId, third.ContentId]);

        (await _user.PostAsync(Enroll(v2, T0.AddDays(1)))).Single().Status.Should().Be("applied");

        var enrollment = (await EnrollmentAsync(fixture, "user-1", _course.CourseId))!;
        enrollment.CourseVersionId.Should().Be(v2.CourseVersionId);
        enrollment.EnrolledAt.Should().Be(T0);
        (await OutboxAsync(fixture, "CourseEnrolled")).Should().ContainSingle();
    }

    [Fact]
    public async Task Enrolment_events_that_cannot_apply_are_ignored_with_a_reason_and_not_recorded()
    {
        var other = await SeedCourseAsync(fixture, "inny", [_first.ContentId]);
        var fizjo = await SeedCourseAsync(fixture, "fizjo", [_first.ContentId], experience: "fizjo");
        var draft = await SeedCourseAsync(fixture, "szkic", [_first.ContentId], state: VersionState.Draft, everPublished: false);
        var deleted = await SeedCourseAsync(fixture, "usuniety", [_first.ContentId]);
        await fixture.WithCatalogAsync(db => db.Courses.IgnoreQueryFilters().Where(c => c.Id == deleted.CourseId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsDeleted, true), Ct));
        Ev[] events =
        [
            Enroll(_course, T0, courseVersionId: Guid.NewGuid()),
            Enroll(_course, T0, courseVersionId: other.CourseVersionId),
            Enroll(draft, T0),
            Enroll(deleted, T0),
            Enroll(fizjo, T0),
            new(Guid.NewGuid(), "course_enrolled", T0, CourseId: _course.CourseId),
            new(Guid.NewGuid(), "course_enrolled", T0, CourseVersionId: _course.CourseVersionId),
        ];

        var results = await _user.PostAsync(events);

        results.Select(r => r.Reason).Should().Equal(
            "unknown_course", "unknown_course", "unknown_course", "unknown_course", "not_in_experience", "invalid_value", "invalid_value");
        results.Should().OnlyContain(r => r.Status == "ignored");
        (await fixture.WithActivityAsync(db => db.ProcessedClientEvents.CountAsync(Ct))).Should().Be(0);
        (await fixture.WithActivityAsync(db => db.Enrollments.CountAsync(Ct))).Should().Be(0);
        (await OutboxCountAsync(fixture)).Should().Be(0);
    }

    [Fact]
    public async Task A_withdrawn_but_once_published_course_version_can_still_be_enrolled()
    {
        await SetCourseVersionStateAsync(fixture, _course.CourseVersionId, VersionState.Withdrawn);

        (await _user.PostAsync(Enroll(_course, T0))).Single().Status.Should().Be("applied", "kolejka offline może wysłać zapis na zastąpioną wersję");
    }

    [Fact]
    public async Task Lesson_opened_sets_the_last_lesson_and_requires_an_enrollment_and_a_lesson_of_its_version()
    {
        var notEnrolled = LessonOpened(_course, _course.LessonIds[0], T0);
        (await _user.PostAsync(notEnrolled)).Should().Equal(EventResult.Ignored(notEnrolled.ClientEventId!.Value, "not_enrolled"));
        await _user.PostAsync(Enroll(_course, T0));

        var outside = LessonOpened(_course, Guid.NewGuid(), T0.AddMinutes(1));
        var missing = new Ev(Guid.NewGuid(), "lesson_opened", T0, CourseId: _course.CourseId);
        var second = LessonOpened(_course, _course.LessonIds[1], T0.AddMinutes(2));
        var results = await _user.PostAsync(outside, missing, second);

        results.Should().Equal(
            EventResult.Ignored(outside.ClientEventId!.Value, "unknown_lesson"),
            EventResult.Ignored(missing.ClientEventId!.Value, "invalid_value"),
            EventResult.Applied(second.ClientEventId!.Value));
        (await EnrollmentAsync(fixture, "user-1", _course.CourseId))!.LastLessonId.Should().Be(_course.LessonIds[1]);
        (await fixture.WithActivityAsync(db => db.ProcessedClientEvents.CountAsync(Ct))).Should().Be(2, "zapis i otwarcie lekcji");

        var first = LessonOpened(_course, _course.LessonIds[0], T0.AddMinutes(3));
        await _user.PostAsync(first);
        (await EnrollmentAsync(fixture, "user-1", _course.CourseId))!.LastLessonId.Should().Be(_course.LessonIds[0]);
        (await _user.PostAsync(first)).Single().Status.Should().Be("duplicate");
    }

    [Fact]
    public async Task A_lesson_of_another_course_version_is_unknown_for_the_enrollment()
    {
        await _user.PostAsync(Enroll(_course, T0));
        var v2 = await AddCourseVersionAsync(fixture, _course.CourseId, 2, [_first.ContentId], state: VersionState.Draft);

        var foreign = LessonOpened(_course, v2.LessonIds[0], T0.AddMinutes(1));

        (await _user.PostAsync(foreign)).Single().Reason.Should().Be("unknown_lesson");
    }

    [Fact]
    public async Task Completing_the_last_lesson_completes_the_course_once()
    {
        await _user.PostAsync(Enroll(_course, T0));

        await _user.PostAsync(Finish(_first, T0.AddMinutes(1)));
        (await EnrollmentAsync(fixture, "user-1", _course.CourseId))!.CompletedAt.Should().BeNull();
        (await OutboxAsync(fixture, "CourseCompleted")).Should().BeEmpty();

        await _user.PostAsync(Finish(_second, T0.AddMinutes(2)));

        (await EnrollmentAsync(fixture, "user-1", _course.CourseId))!.CompletedAt.Should().Be(T0.AddMinutes(2));
        var completed = (await OutboxAsync(fixture, "CourseCompleted")).Single();
        completed.GetProperty("userId").GetString().Should().Be("user-1");
        completed.GetProperty("courseId").GetGuid().Should().Be(_course.CourseId);
        completed.GetProperty("courseVersionId").GetGuid().Should().Be(_course.CourseVersionId);
        completed.GetProperty("language").GetString().Should().Be("pl");
        completed.GetProperty("occurredAt").GetDateTimeOffset().Should().Be(T0.AddMinutes(2));

        await _user.PostAsync(Finish(_second, T0.AddMinutes(3)), Finish(_first, T0.AddMinutes(4)), Enroll(_course, T0.AddMinutes(5)));

        (await OutboxAsync(fixture, "CourseCompleted")).Should().ContainSingle();
        (await EnrollmentAsync(fixture, "user-1", _course.CourseId))!.CompletedAt.Should().Be(T0.AddMinutes(2));
    }

    [Fact]
    public async Task Lessons_completed_before_enrolling_count()
    {
        await _user.PostAsync(Finish(_first, T0), Finish(_second, T0.AddMinutes(1)));
        (await fixture.WithActivityAsync(db => db.Enrollments.CountAsync(Ct))).Should().Be(0, "ukończenie bez zapisu nie tworzy zapisu");
        (await OutboxAsync(fixture, "CourseCompleted")).Should().BeEmpty();

        await _user.PostAsync(Enroll(_course, T0.AddMinutes(2)));

        (await EnrollmentAsync(fixture, "user-1", _course.CourseId))!.CompletedAt.Should().Be(T0.AddMinutes(2));
        (await OutboxAsync(fixture, "CourseEnrolled")).Should().ContainSingle();
        (await OutboxAsync(fixture, "CourseCompleted")).Should().ContainSingle();
    }

    [Fact]
    public async Task Moving_to_a_version_whose_lessons_are_all_completed_completes_the_course()
    {
        await _user.PostAsync(Enroll(_course, T0), Finish(_first, T0.AddMinutes(1)));
        await SetCourseVersionStateAsync(fixture, _course.CourseVersionId, VersionState.Withdrawn);
        var v2 = await AddCourseVersionAsync(fixture, _course.CourseId, 2, [_first.ContentId]);

        await _user.PostAsync(Enroll(v2, T0.AddMinutes(2)));

        (await EnrollmentAsync(fixture, "user-1", _course.CourseId))!.CompletedAt.Should().Be(T0.AddMinutes(2));
        var completed = (await OutboxAsync(fixture, "CourseCompleted")).Single();
        completed.GetProperty("courseVersionId").GetGuid().Should().Be(v2.CourseVersionId);
    }

    [Fact]
    public async Task Completing_a_lesson_content_without_an_enrollment_creates_none()
    {
        await _user.PostAsync(Finish(_first, T0));

        (await fixture.WithActivityAsync(db => db.Enrollments.CountAsync(Ct))).Should().Be(0);
        (await OutboxAsync(fixture, "ContentCompleted")).Should().ContainSingle();
        (await OutboxAsync(fixture, "CourseCompleted")).Should().BeEmpty();
    }

    [Fact]
    public async Task A_quiz_that_completes_the_last_lesson_completes_the_course()
    {
        var quiz = Guid.Parse("0198b000-0000-7000-8000-0000000000cc");
        var quizLesson = await SeedRuleAsync(fixture, "lekcja-quiz", percent: null, minSec: null, quizzes: [quiz]);
        var course = await SeedCourseAsync(fixture, "kurs-quiz", [_first.ContentId, quizLesson.ContentId]);
        await _user.PostAsync(Enroll(course, T0), Finish(_first, T0.AddMinutes(1)), Opened(quizLesson, T0.AddMinutes(2)));

        await CompleteQuizAsync(fixture, "user-1", quiz, T0.AddMinutes(3));

        (await EnrollmentAsync(fixture, "user-1", course.CourseId))!.CompletedAt.Should().Be(T0.AddMinutes(3));
        (await OutboxAsync(fixture, "CourseCompleted")).Should().ContainSingle();
    }

    [Fact]
    public async Task The_last_lesson_of_a_superseded_version_completes_the_course_even_if_the_new_version_lacks_it()
    {
        // Zapis na v1 {A, B}; autor publikuje v2 {A, C}. Ukończenie B (już nie w opublikowanej wersji) kończy kurs zapisu.
        await _user.PostAsync(Enroll(_course, T0), Finish(_first, T0.AddMinutes(1)));
        await SetCourseVersionStateAsync(fixture, _course.CourseVersionId, VersionState.Withdrawn);
        var third = await SeedContentAsync(fixture, "lekcja-3");
        await AddCourseVersionAsync(fixture, _course.CourseId, 2, [_first.ContentId, third.ContentId]);

        await _user.PostAsync(Finish(_second, T0.AddMinutes(2)));

        (await EnrollmentAsync(fixture, "user-1", _course.CourseId))!.CompletedAt.Should().Be(T0.AddMinutes(2));
        var completed = (await OutboxAsync(fixture, "CourseCompleted")).Single();
        completed.GetProperty("courseVersionId").GetGuid().Should().Be(_course.CourseVersionId, "kurs wersji, na którą jest zapis");
    }

    [Fact]
    public async Task The_last_lesson_of_a_withdrawn_course_completes_the_course_once()
    {
        await _user.PostAsync(Enroll(_course, T0), Finish(_first, T0.AddMinutes(1)));
        await SetCourseVersionStateAsync(fixture, _course.CourseVersionId, VersionState.Withdrawn);

        await _user.PostAsync(Finish(_second, T0.AddMinutes(2)), Finish(_second, T0.AddMinutes(3)));

        (await EnrollmentAsync(fixture, "user-1", _course.CourseId))!.CompletedAt.Should().Be(T0.AddMinutes(2));
        (await OutboxAsync(fixture, "CourseCompleted")).Should().ContainSingle();
    }

    [Fact]
    public async Task A_completion_completes_exactly_the_open_enrollments_whose_version_contains_the_content()
    {
        var third = await SeedContentAsync(fixture, "lekcja-3");
        var onlyFirst = await SeedCourseAsync(fixture, "tylko-1", [_first.ContentId]);
        var onlyThird = await SeedCourseAsync(fixture, "tylko-3", [third.ContentId]);
        await _user.PostAsync(Enroll(_course, T0), Enroll(onlyFirst, T0), Enroll(onlyThird, T0));

        await _user.PostAsync(Finish(_first, T0.AddMinutes(1)));

        (await EnrollmentAsync(fixture, "user-1", onlyFirst.CourseId))!.CompletedAt.Should().Be(T0.AddMinutes(1));
        (await EnrollmentAsync(fixture, "user-1", _course.CourseId))!.CompletedAt.Should().BeNull("lekcja 2 nieukończona");
        (await EnrollmentAsync(fixture, "user-1", onlyThird.CourseId))!.CompletedAt.Should().BeNull();
        (await OutboxAsync(fixture, "CourseCompleted")).Single().GetProperty("courseId").GetGuid().Should().Be(onlyFirst.CourseId);
    }

    [Fact]
    public async Task Another_users_completions_do_not_count()
    {
        using var other = fixture.User("user-2");
        await _user.PostAsync(Enroll(_course, T0), Finish(_first, T0.AddMinutes(1)));

        await other.PostAsync(Finish(_second, T0.AddMinutes(2)), Finish(_first, T0.AddMinutes(3)));

        (await EnrollmentAsync(fixture, "user-1", _course.CourseId))!.CompletedAt.Should().BeNull();
        (await OutboxAsync(fixture, "CourseCompleted")).Should().BeEmpty("user-2 nie jest zapisany");
    }
}
