using Materials.Activity.Application.Features.Completion;
using Materials.Activity.Domain.CatalogView;
using Materials.Activity.Domain.Common;
using Materials.Activity.Domain.Progress;
using Materials.Activity.Infrastructure.Persistence.ReadModel;
using Materials.Tests.Integration.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using static Materials.Tests.Integration.Activity.ActivityApi;

namespace Materials.Tests.Integration.Activity;

/// <summary>
/// Reguła ukończenia istnieje raz, w <see cref="CompletionPolicy"/>; zapis stosuje ją blokującym odczytem quizów i warunkowym
/// <c>UPDATE</c>. Dla tej samej macierzy przypadków wynik ścieżki bazy danych musi być równy wynikowi polityki w pamięci
/// (<see cref="ProgressSnapshot.CompleteIfSatisfied"/>).
/// </summary>
[Collection("app")]
public class CompletionPolicyParityTests(MaterialsAppFixture fixture)
{
    public static TheoryData<int?, int?, int, int, int, long, bool> Cases()
    {
        var data = new TheoryData<int?, int?, int, int, int, long, bool>();
        foreach (var percent in new int?[] { null, 80 })
        foreach (var minSec in new int?[] { null, 60 })
        foreach (var (quizzes, passed) in new[] { (0, 0), (2, 1), (2, 2) })
        foreach (var storedPercent in new[] { 79, 80 })
        foreach (var storedSec in new long[] { 59, 60 })
        foreach (var completed in new[] { false, true })
            data.Add(percent, minSec, quizzes, passed, storedPercent, storedSec, completed);
        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task The_database_path_completes_exactly_when_the_policy_in_memory_does(
        int? percent, int? minSec, int quizzes, int passed, int storedPercent, long storedSec, bool alreadyCompleted)
    {
        var userId = "parity-" + Guid.NewGuid().ToString("N")[..12];
        var contentId = Guid.CreateVersion7();
        var required = Enumerable.Range(0, quizzes).Select(_ => Guid.CreateVersion7()).ToArray();
        var version = new VersionFacts(contentId, Guid.CreateVersion7(), "pl", percent, minSec, required, ["mental"]);
        var at = T0.AddMinutes(5);
        await fixture.WithActivityAsync(async db =>
        {
            db.UserContentStates.Add(new UserContentState
            {
                Id = Guid.CreateVersion7(), UserId = userId, ContentId = contentId, LastVersionId = version.VersionId,
                ProgressPercent = storedPercent, TimeSpentSec = storedSec,
                Status = alreadyCompleted ? UserContentStatus.Completed : UserContentStatus.Started,
                CompletedAt = alreadyCompleted ? T0 : null, FirstOpenedAt = T0, LastActivityAt = T0, ClientUpdatedAt = T0,
            });
            db.UserQuizCompletions.AddRange(required.Take(passed).Append(Guid.CreateVersion7())
                .Select(q => new UserQuizCompletion { Id = Guid.CreateVersion7(), UserId = userId, QuizId = q, CompletedAt = T0 }));
            await db.SaveChangesAsync(Ct);
        });

        var snapshot = ProgressSnapshot.Start(new ProgressEntry(version, T0, null, null, null)) with
        {
            ProgressPercent = storedPercent, TimeSpentSec = storedSec,
            Status = alreadyCompleted ? UserContentStatus.Completed : UserContentStatus.Started,
            CompletedAt = alreadyCompleted ? T0 : null,
        };
        var expected = snapshot.CompleteIfSatisfied(version.Completion, [.. required.Take(passed)], at);

        bool completedNow;
        await using (var scope = fixture.CreateScope())
        {
            completedNow = await scope.ServiceProvider.GetRequiredService<ContentCompletion>()
                .EvaluateAsync(ContentProgress.Of(UserId.From(userId), contentId), version, at, Ct);
        }

        var stored = await StateAsync(fixture, userId, contentId);
        (stored.Status, stored.CompletedAt).Should().Be((expected.Status, expected.CompletedAt));
        completedNow.Should().Be(!alreadyCompleted && expected.Status == UserContentStatus.Completed);
    }
}
