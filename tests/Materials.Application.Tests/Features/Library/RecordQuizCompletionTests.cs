using Materials.Application.Features.Library.Quizzes.RecordQuizCompletion;
using Materials.Application.Tests.Fakes;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Progress.Events;
using Materials.Domain.Library.Quizzes;

namespace Materials.Application.Tests.Features.Library;

/// <summary>
/// Zaliczenie quizu z wiadomości serwisu testów: wiadomość bez pól odrzucona, pierwsze zaliczenie zapisane i jawnie odnotowane
/// w postępie materiałów, które go wymagają; kolejne dostarczenie — najwcześniejszy czas, bez dalszych kroków.
/// </summary>
public class RecordQuizCompletionTests
{
    private static readonly Guid Quiz = Guid.NewGuid();
    private static readonly UserId User = UserId.From("user-1");

    private readonly PipelineHarness _app = new();

    /// <summary>Jak konsument w Workerze: tożsamość systemowa bez <c>sub</c>, z zakresem przypadku użycia.</summary>
    public RecordQuizCompletionTests() => _app.WithScopes(MaterialsScopes.Activity).User.Subject = null;

    [Fact]
    public async Task The_first_completion_is_recorded_and_a_later_delivery_keeps_the_earliest_time()
    {
        var first = FakeClock.T0.AddMinutes(-10);

        (await _app.SendAsync(new RecordQuizCompletion("user-1", Quiz, first, Guid.NewGuid()))).IsSuccess.Should().BeTrue();
        (await _app.SendAsync(new RecordQuizCompletion("user-1", Quiz, first.AddMinutes(5), Guid.NewGuid()))).IsSuccess.Should().BeTrue();

        _app.Quizzes.Items.Should().ContainSingle().Which.CompletedAt.Should().Be(first);
    }

    [Fact]
    public async Task A_first_completion_completes_the_started_contents_that_require_it_and_notes_them_for_courses()
    {
        var contentId = Guid.NewGuid();
        var version = _app.Catalog.Version(contentId, percent: null, minSec: null, quizzes: [Quiz]);
        var progress = ContentProgress.NotStarted(User, contentId);
        progress.Open(version, ProgressReport.Opening(FakeClock.T0.AddMinutes(-20), FakeClock.T0), PassedQuizzes.Of([]));
        progress.ClearDomainEvents();
        _app.Progresses.Store.Add(progress);
        _app.Progresses.Store.Commit();

        await _app.SendAsync(new RecordQuizCompletion("user-1", Quiz, FakeClock.T0.AddMinutes(-5), Guid.NewGuid()));

        progress.DomainEvents.Should().Equal(new ContentCompleted(User, contentId, version.VersionId, Lang("pl"), FakeClock.T0.AddMinutes(-5)));
        _app.Learners.Items.Should().ContainSingle("zaliczenie dotyka wiersza szeregującego użytkownika");
    }

    [Fact]
    public async Task A_completion_time_from_the_future_is_clamped_to_the_server_clock()
    {
        await _app.SendAsync(new RecordQuizCompletion("user-1", Quiz, FakeClock.T0.AddDays(1), Guid.NewGuid()));

        _app.Quizzes.Items.Single().CompletedAt.Should().Be(FakeClock.T0);
    }

    [Theory]
    [InlineData("")]
    [InlineData("uuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuu")]
    public async Task A_message_without_a_well_formed_user_is_invalid(string userId)
        => (await _app.SendAsync(new RecordQuizCompletion(userId, Quiz, FakeClock.T0, Guid.NewGuid()))).Failure.Should().Be(QuizCompletionErrors.InvalidMessage);

    [Fact]
    public async Task A_message_without_quiz_event_id_or_completion_time_is_invalid_and_records_nothing()
    {
        (await _app.SendAsync(new RecordQuizCompletion("user-1", Guid.Empty, FakeClock.T0, Guid.NewGuid()))).Failure.Should().Be(QuizCompletionErrors.InvalidMessage);
        (await _app.SendAsync(new RecordQuizCompletion("user-1", Quiz, FakeClock.T0, Guid.Empty))).Failure.Should().Be(QuizCompletionErrors.InvalidMessage);
        (await _app.SendAsync(new RecordQuizCompletion("user-1", Quiz, default, Guid.NewGuid()))).Failure.Should().Be(QuizCompletionErrors.InvalidMessage);

        _app.Quizzes.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task In_the_consumer_transaction_a_lost_race_is_an_exception_for_the_message_retry()
    {
        _app.UnitOfWork.HasActiveTransaction = true;
        _app.UnitOfWork.SaveFailures.Enqueue(new DuplicateKeyException());

        var send = () => _app.SendAsync(new RecordQuizCompletion("user-1", Quiz, FakeClock.T0, Guid.NewGuid()));

        await send.Should().ThrowAsync<DuplicateKeyException>();
        _app.UnitOfWork.Log.Should().Equal("begin", "save", "rollback");
    }
}
