using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.IntegrationTests.Library.ActivityApi;
using static Materials.IntegrationTests.Library.CompletionConcurrencyTests;
using static Materials.IntegrationTests.Library.LibraryApi;

namespace Materials.IntegrationTests.Library;

/// <summary>
/// Ukończenie kursu pod współbieżnością. Sprawdzenie „czy wszystkie lekcje ukończone” czyta zapisy i ukończenia blokująco
/// i dopiero po zapisie zmiany, która je wywołała (ukończenia materiału, zapisu na kurs) — z dwóch równoległych transakcji
/// przynajmniej jedna widzi drugą, a wersja wiersza zapisu przepuszcza jedno ukończenie kursu.
/// </summary>
[Collection("app")]
public class CourseCompletionConcurrencyTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task The_last_two_lessons_completing_concurrently_complete_the_course_once()
    {
        // A zapisał postęp lekcji 1 i stoi przed zapisem jej ukończenia. B kończy lekcję 2 i przy sprawdzeniu kursu czeka na
        // wiersz lekcji 1. Po zwolnieniu A sprawdza kurs i czeka na wiersz lekcji 2: baza wycofuje jedną transakcję
        // (zakleszczenie), potok wykonuje ją ponownie, a ona widzi zatwierdzone ukończenie drugiej — kurs kończy się raz.
        var first = await SeedContentAsync(fixture, "lekcja-1");
        var second = await SeedContentAsync(fixture, "lekcja-2");
        var course = await SeedCourseAsync(fixture, "kurs", [first.ContentId, second.ContentId]);
        using var user = fixture.User("user-1");
        await user.PostAsync(Enroll(course, T0));

        var gate = new PauseBeforeCommand(IsCompletionUpdate);
        await using var hostA = fixture.WithDbInterceptor(gate);
        using var clientA = fixture.CreateClient(TestIdentity.Reader("user-1", "mental", "pl"), hostA);
        var a = Finish(first, T0.AddMinutes(1));
        var b = Finish(second, T0.AddMinutes(2));

        var batchA = clientA.PostAsync(a);
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        var batchB = user.PostAsync(b);
        await Task.Delay(300, Ct);
        batchB.IsCompleted.Should().BeFalse("sprawdzenie kursu po lekcji 2 czeka na niezatwierdzony wiersz lekcji 1");
        gate.Release.SetResult();

        (await batchA).Should().Equal(EventResult.Applied(a.ClientEventId!.Value));
        (await batchB).Should().Equal(EventResult.Applied(b.ClientEventId!.Value));
        var completedAt = (await EnrollmentAsync(fixture, "user-1", course.CourseId))!.CompletedAt;
        completedAt.Should().BeOneOf(T0.AddMinutes(1), T0.AddMinutes(2));
        (await OutboxAsync(fixture, "ContentCompleted")).Should().HaveCount(2);
        (await OutboxAsync(fixture, "CourseCompleted")).Should().ContainSingle()
            .Which.GetProperty("occurredAt").GetDateTimeOffset().Should().Be(completedAt!.Value);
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
            var results = await Task.WhenAll(clients.Select(x => x.Client.PostAsync(
                Progress(x.Content, T0.AddMinutes(1), percent: 50, delta: 30), Finish(x.Content, T0.AddMinutes(2)))));

            results.SelectMany(r => r).Should().OnlyContain(r => r.Status == "applied");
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
                enrolling[i].PostAsync(Enroll(course, T0.AddMinutes(1))),
                finishing[i].PostAsync(Finish(second, T0.AddMinutes(1))),
            }));

            results.SelectMany(r => r).Should().OnlyContain(r => r.Status == "applied");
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
