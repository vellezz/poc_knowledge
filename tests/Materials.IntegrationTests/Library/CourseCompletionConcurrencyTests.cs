using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.IntegrationTests.Library.ActivityApi;
using static Materials.IntegrationTests.Library.LibraryApi;

namespace Materials.IntegrationTests.Library;

/// <summary>
/// Ukończenie kursu pod współbieżnością. Każde rozstrzygnięcie (ukończenie lekcji, zapis, przeniesienie zapisu) zmienia wiersz
/// uczestnika kursów użytkownika, więc wersja tego wiersza je szereguje: przegrany wykonuje się ponownie i widzi zwycięzcę —
/// bez blokujących odczytów i bez zakleszczeń.
/// </summary>
[Collection("app")]
public class CourseCompletionConcurrencyTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task The_last_two_lessons_completing_concurrently_complete_the_course_once_without_a_deadlock()
    {
        // A ukończył lekcję 1 w pamięci i stoi przed zapisem (także wiersza uczestnika). B kończy lekcję 2 i zatwierdza. Zapis A
        // przegrywa na wersji wiersza uczestnika; ponowione A widzi lekcję 2 i kończy kurs — w czasie ostatniej lekcji.
        var first = await SeedContentAsync(fixture, "lekcja-1");
        var second = await SeedContentAsync(fixture, "lekcja-2");
        var course = await SeedCourseAsync(fixture, "kurs", [first.ContentId, second.ContentId]);
        using var user = fixture.User("user-1");
        await user.PostAsync(Enroll(course, T0));

        var gate = new PauseBeforeCommand(sql => sql.Contains("UPDATE [materials].[lrner_learner]", StringComparison.Ordinal));
        var failedA = new MatchingCommands(_ => true);
        var failedB = new MatchingCommands(_ => true);
        await using var hostA = fixture.WithDbInterceptor(gate).WithDbInterceptor(failedA);
        await using var hostB = fixture.WithDbInterceptor(failedB);
        using var clientA = fixture.CreateClient(TestIdentity.Reader("user-1", "mental", "pl"), hostA);
        using var clientB = fixture.CreateClient(TestIdentity.Reader("user-1", "mental", "pl"), hostB);
        var a = Finish(first, T0.AddMinutes(1));
        var b = Finish(second, T0.AddMinutes(2));

        var batchA = clientA.PostAsync(a);
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        (await clientB.PostAsync(b)).Should().Equal(EventResult.Applied(b.ClientEventId!.Value));
        gate.Release.SetResult();

        (await batchA).Should().Equal(EventResult.Applied(a.ClientEventId!.Value));
        failedA.Failed.Should().Be(0, "bez zakleszczenia: przegrana to wersja wiersza, nie błąd polecenia");
        failedB.Failed.Should().Be(0, "bez zakleszczenia i ponowień");
        (await EnrollmentAsync(fixture, "user-1", course.CourseId))!.CompletedAt.Should().Be(T0.AddMinutes(2));
        (await OutboxAsync(fixture, "ContentCompleted")).Should().HaveCount(2);
        (await OutboxAsync(fixture, "CourseCompleted")).Should().ContainSingle()
            .Which.GetProperty("occurredAt").GetDateTimeOffset().Should().Be(T0.AddMinutes(2));
    }

    [Fact]
    public async Task Two_parallel_first_enrolments_in_the_same_course_create_one_enrollment()
    {
        // A stoi przed wstawieniem zapisu; B zapisuje na ten sam kurs i zatwierdza. Wstawienie A przegrywa na indeksie unikalnym,
        // ponowione A przenosi istniejący zapis (ta sama wersja: bez zmian). Oba zdarzenia zastosowane, jeden zapis, jedno zdarzenie.
        var lesson = await SeedContentAsync(fixture, "lekcja");
        var course = await SeedCourseAsync(fixture, "kurs", [lesson.ContentId]);
        var gate = new PauseBeforeCommand(sql => sql.Contains("INSERT INTO [materials].[enrol_enrollment]", StringComparison.Ordinal));
        await using var hostA = fixture.WithDbInterceptor(gate);
        using var clientA = fixture.CreateClient(TestIdentity.Reader("user-1", "mental", "pl"), hostA);
        using var clientB = fixture.User("user-1");
        var a = Enroll(course, T0);
        var b = Enroll(course, T0.AddMinutes(1));

        var batchA = clientA.PostAsync(a);
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        (await clientB.PostAsync(b)).Should().Equal(EventResult.Applied(b.ClientEventId!.Value));
        gate.Release.SetResult();

        (await batchA).Should().Equal(EventResult.Applied(a.ClientEventId!.Value));
        (await fixture.WithTestDbAsync(db => db.Enrollments.CountAsync(Ct))).Should().Be(1);
        (await EnrollmentAsync(fixture, "user-1", course.CourseId))!.EnrolledAt.Should().Be(T0.AddMinutes(1), "zapis B powstał pierwszy");
        (await OutboxAsync(fixture, "CourseEnrolled")).Should().ContainSingle();
        (await fixture.WithTestDbAsync(db => db.ProcessedClientEvents.CountAsync(Ct))).Should().Be(2);
    }

    [Fact]
    public async Task All_lessons_completed_in_parallel_batches_complete_the_course_exactly_once()
    {
        const int lessons = 6;
        var contents = new List<SeededContent>();
        for (var i = 0; i < lessons; i++)
            contents.Add(await SeedContentAsync(fixture, $"lekcja-{i}"));
        var course = await SeedCourseAsync(fixture, "kurs", [.. contents.Select(c => c.ContentId)]);
        var users = new[] { "user-1", "user-2", "user-3" };
        foreach (var user in users)
        {
            using var client = fixture.User(user);
            await client.PostAsync(Enroll(course, T0));
        }

        var clients = users.SelectMany(u => contents.Select(c => (User: u, Content: c, Client: fixture.User(u)))).ToList();
        try
        {
            var results = await Task.WhenAll(clients.Select(x => x.Client.PostRetryingAsync(
                Progress(x.Content, T0.AddMinutes(1), percent: 50, delta: 30), Finish(x.Content, T0.AddMinutes(2)))));

            results.SelectMany(r => r).Should().OnlyContain(r => r.Status == "applied" || r.Status == "duplicate");
            var enrollments = await fixture.WithTestDbAsync(db => db.Enrollments.AsNoTracking().ToListAsync(Ct));
            enrollments.Should().HaveCount(users.Length).And.OnlyContain(e => e.CompletedAt == T0.AddMinutes(2));
            (await OutboxAsync(fixture, "CourseCompleted")).Select(m => m.GetProperty("userId").GetString())
                .Should().BeEquivalentTo(users, "każdy użytkownik dokładnie raz");
            (await OutboxAsync(fixture, "ContentCompleted")).Should().HaveCount(users.Length * lessons);
        }
        finally
        {
            clients.ForEach(x => x.Client.Dispose());
        }
    }

    [Fact]
    public async Task Enrolling_while_the_last_lesson_completes_completes_the_course_exactly_once()
    {
        var first = await SeedContentAsync(fixture, "lekcja-1");
        var second = await SeedContentAsync(fixture, "lekcja-2");
        var course = await SeedCourseAsync(fixture, "kurs", [first.ContentId, second.ContentId]);
        var users = Enumerable.Range(1, 10).Select(i => $"user-{i}").ToList();
        var enrolling = users.Select(u => fixture.User(u)).ToList();
        var finishing = users.Select(u => fixture.User(u)).ToList();
        try
        {
            await Task.WhenAll(enrolling.Select(c => c.PostAsync(Finish(first, T0))));

            var results = await Task.WhenAll(users.SelectMany((_, i) => new[]
            {
                enrolling[i].PostRetryingAsync(Enroll(course, T0.AddMinutes(1))),
                finishing[i].PostRetryingAsync(Finish(second, T0.AddMinutes(1))),
            }));

            results.SelectMany(r => r).Should().OnlyContain(r => r.Status == "applied" || r.Status == "duplicate");
            var enrollments = await fixture.WithTestDbAsync(db => db.Enrollments.AsNoTracking().ToListAsync(Ct));
            enrollments.Should().HaveCount(users.Count).And.OnlyContain(e => e.CompletedAt != null, "żadne ukończenie nie zginęło");
            (await OutboxAsync(fixture, "CourseCompleted")).Select(m => m.GetProperty("userId").GetString())
                .Should().BeEquivalentTo(users, "każdy użytkownik dokładnie raz");
        }
        finally
        {
            enrolling.ForEach(c => c.Dispose());
            finishing.ForEach(c => c.Dispose());
        }
    }
}
