using Materials.Application.Library.Completion;
using Materials.Application.Tests.Fakes;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Enrollments;
using Materials.Domain.Library.Enrollments.Events;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Progress.Events;
using Materials.Domain.Library.Quizzes;
using Materials.Domain.Library.Quizzes.Events;

namespace Materials.Application.Tests.Library;

/// <summary>
/// Reakcje ukończenia (handlery zdarzeń domenowych w tej samej jednostce pracy): postęp albo quiz → ukończenie materiału,
/// ukończenie materiału albo zapis na kurs → ukończenie kursu.
/// </summary>
public class CompletionReactionTests
{
    private static readonly UserId User = UserId.From("user-1");
    private static readonly DateTimeOffset At = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private readonly FakeContentProgressRepository _progresses = new();
    private readonly FakeQuizCompletionRepository _quizzes = new();
    private readonly FakeEnrollmentRepository _enrollments = new();
    private readonly FakeCatalogFacts _catalog = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ContentProgress Progress(Guid contentId, Domain.Library.CatalogView.VersionFacts version, int percent, int seconds = 0)
    {
        var progress = ContentProgress.StartWithReport(User, version, new ProgressReport(At, percent, null, seconds));
        progress.ClearDomainEvents();
        _progresses.Store.Add(progress);
        _progresses.Store.Commit();
        return progress;
    }

    private void Passed(Guid quiz)
    {
        _quizzes.Store.Add(QuizCompletion.Record(User, quiz, At));
        _quizzes.Store.Commit();
    }

    [Fact]
    public async Task Recorded_progress_completes_the_content_when_the_reading_threshold_and_the_quizzes_are_met()
    {
        var quiz = Guid.NewGuid();
        var contentId = Guid.NewGuid();
        var version = _catalog.Version(contentId, percent: 80, minSec: null, quizzes: [quiz]);
        var progress = Progress(contentId, version, 90);
        var reaction = new CompleteContentAfterProgress(_progresses, _quizzes, _catalog);

        await reaction.HandleAsync(new ProgressRecorded(User, contentId, version.VersionId, At), Ct);
        progress.Status.Should().Be(UserContentStatus.Started, "quiz jeszcze niezaliczony");

        Passed(quiz);
        await reaction.HandleAsync(new ProgressRecorded(User, contentId, version.VersionId, At.AddMinutes(1)), Ct);

        progress.DomainEvents.Should().Equal(new ContentCompleted(User, contentId, version.VersionId, "pl", At.AddMinutes(1)));
    }

    [Fact]
    public async Task A_passed_quiz_completes_unfinished_contents_whose_latest_version_requires_it_with_one_catalog_call()
    {
        var quiz = Guid.NewGuid();
        var requiring = Guid.NewGuid();
        var other = Guid.NewGuid();
        var requiringProgress = Progress(requiring, _catalog.Version(requiring, percent: null, minSec: null, quizzes: [quiz]), 0);
        var otherProgress = Progress(other, _catalog.Version(other, percent: null, minSec: null, quizzes: [Guid.NewGuid()]), 0);
        Passed(quiz);

        await new CompleteContentsRequiringPassedQuiz(_progresses, _quizzes, _catalog).HandleAsync(new QuizPassed(User, quiz, At.AddMinutes(5)), Ct);

        (requiringProgress.Status, requiringProgress.CompletedAt).Should().Be((UserContentStatus.Completed, (DateTimeOffset?)At.AddMinutes(5)));
        otherProgress.Status.Should().Be(UserContentStatus.Started);
        _catalog.VersionBatches.Should().Be(1);
    }

    [Fact]
    public async Task A_completed_content_completes_open_enrollments_whose_course_teaches_it_once_every_lesson_is_completed()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var course = _catalog.Course(first, second);
        var enrollment = Enrollment.Enroll(User, course, At);
        enrollment.ClearDomainEvents();
        _enrollments.Store.Add(enrollment);
        _enrollments.Store.Commit();
        var firstVersion = _catalog.Version(first, percent: 10, minSec: null);
        var reaction = new CompleteCoursesTeachingCompletedContent(_enrollments, _progresses, _catalog);

        Progress(first, firstVersion, 50).CompleteWhenSatisfied(firstVersion, 0, At);
        await reaction.HandleAsync(new ContentCompleted(User, first, firstVersion.VersionId, "pl", At), Ct);
        enrollment.CompletedAt.Should().BeNull("druga lekcja nieukończona");

        var secondVersion = _catalog.Version(second, percent: 10, minSec: null);
        Progress(second, secondVersion, 50).CompleteWhenSatisfied(secondVersion, 0, At.AddMinutes(1));
        await reaction.HandleAsync(new ContentCompleted(User, second, secondVersion.VersionId, "pl", At.AddMinutes(1)), Ct);

        enrollment.DomainEvents.Should().Equal(new CourseCompleted(User, course.CourseId, course.CourseVersionId, "pl", At.AddMinutes(1)));
    }

    [Fact]
    public async Task Enrolling_after_every_lesson_was_completed_completes_the_course_at_the_enrollment_time()
    {
        var lesson = Guid.NewGuid();
        var course = _catalog.Course(lesson);
        var version = _catalog.Version(lesson, percent: 10, minSec: null);
        Progress(lesson, version, 50).CompleteWhenSatisfied(version, 0, At);
        var enrollment = Enrollment.Enroll(User, course, At.AddDays(1));
        enrollment.ClearDomainEvents();
        _enrollments.Store.Add(enrollment);
        _enrollments.Store.Commit();
        var reaction = new CompleteCourseOfChangedEnrollment(_enrollments, _progresses, _catalog);

        await reaction.HandleAsync(new CourseEnrolled(User, course.CourseId, course.CourseVersionId, "pl", At.AddDays(1)), Ct);
        await reaction.HandleAsync(new EnrollmentMoved(User, course.CourseId, course.CourseVersionId, At.AddDays(2)), Ct);

        enrollment.CompletedAt.Should().Be(At.AddDays(1));
        enrollment.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<CourseCompleted>();
    }
}
