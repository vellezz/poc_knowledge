using Materials.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.Tests.Integration.Activity.ActivityApi;
using static Materials.Tests.Integration.Activity.CompletionConcurrencyTests;
using static Materials.Tests.Integration.Activity.LibraryApi;

namespace Materials.Tests.Integration.Activity;

/// <summary>
/// Ukończenie kursu pod współbieżnością. Zdarzenie dotyczące lekcji kursu, na który użytkownik jest zapisany, najpierw
/// blokuje wiersz zapisu (UPDLOCK), dopiero potem zmienia stan materiału — więc sprawdzenia „czy wszystkie lekcje
/// ukończone” dla jednego zapisu idą po kolei, a drugie widzi zatwierdzone ukończenie pierwszego.
/// </summary>
[Collection("app")]
public class CourseCompletionConcurrencyTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task The_last_two_lessons_completing_concurrently_complete_the_course_once_without_a_deadlock()
    {
        // A trzyma zapis na kurs i stan lekcji 1, stoi przed ukończeniem. B (lekcja 2) musi czekać na zapis, zanim dotknie
        // stanu lekcji 2 — gdyby nie czekał, oba sprawdzenia mogłyby uznać drugą lekcję za nieukończoną (albo zakleszczyć się).
        var first = await SeedContentAsync(fixture, "lekcja-1");
        var second = await SeedContentAsync(fixture, "lekcja-2");
        var course = await SeedCourseAsync(fixture, "kurs", [first.ContentId, second.ContentId]);
        using var user = fixture.User("user-1");
        await user.PostAsync(Enroll(course, T0));

        var gate = new PauseBeforeCommand(IsCompletionUpdate);
        var failedA = new MatchingCommands(_ => true);
        var failedB = new MatchingCommands(_ => true);
        var stateCommandsB = new MatchingCommands(sql => sql.Contains("ucsta_user_content_state", StringComparison.Ordinal));
        await using var hostA = fixture.WithActivityInterceptor(gate).WithActivityInterceptor(failedA);
        await using var hostB = fixture.WithActivityInterceptor(failedB).WithActivityInterceptor(stateCommandsB);
        using var clientA = fixture.CreateClient(TestIdentity.Reader("user-1", "mental", "pl"), hostA);
        using var clientB = fixture.CreateClient(TestIdentity.Reader("user-1", "mental", "pl"), hostB);
        var a = Finish(first, T0.AddMinutes(1));
        var b = Finish(second, T0.AddMinutes(2));

        var batchA = clientA.PostAsync(a);
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        var batchB = clientB.PostAsync(b);
        await Task.Delay(300, Ct);
        batchB.IsCompleted.Should().BeFalse("B czeka na zapis na kurs zablokowany przez A");
        stateCommandsB.Count.Should().Be(0, "B nie dotknął stanu lekcji, zanim dostał blokadę zapisu");
        gate.Release.SetResult();

        (await batchA).Should().Equal(EventResult.Applied(a.ClientEventId!.Value));
        (await batchB).Should().Equal(EventResult.Applied(b.ClientEventId!.Value));
        failedA.Failed.Should().Be(0, "bez zakleszczenia i ponowień");
        failedB.Failed.Should().Be(0, "bez zakleszczenia i ponowień");
        (await EnrollmentAsync(fixture, "user-1", course.CourseId))!.CompletedAt.Should().Be(T0.AddMinutes(2));
        (await OutboxAsync(fixture, "ContentCompleted")).Should().HaveCount(2);
        (await OutboxAsync(fixture, "CourseCompleted")).Should().ContainSingle();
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
            var enrollments = await fixture.WithActivityAsync(db => db.Enrollments.AsNoTracking().ToListAsync(Ct));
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
            var enrollments = await fixture.WithActivityAsync(db => db.Enrollments.AsNoTracking().ToListAsync(Ct));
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
