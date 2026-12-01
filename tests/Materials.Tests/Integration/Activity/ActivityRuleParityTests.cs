using Materials.Activity.Application.Common;
using Materials.Activity.Domain.CatalogView;
using Materials.Activity.Domain.Common;
using Materials.Activity.Domain.Progress;
using Materials.Activity.Domain.Quizzes;
using Materials.Activity.Domain.Ratings;
using Materials.Activity.Infrastructure.Persistence.ReadModel;
using Materials.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Materials.Tests.Integration.Activity.ActivityApi;

namespace Materials.Tests.Integration.Activity;

/// <summary>
/// Reguły zapisu Aktywności istnieją raz, w domenie; repozytoria stosują je poleceniami zbiorowymi. Dla tych samych danych
/// wynik ścieżki bazy danych musi być równy wynikowi reguły w pamięci: łączenie postępu (<see cref="ProgressSnapshot.Start"/>
/// i <see cref="ProgressSnapshot.Merge"/>), „wygrywa najpóźniejszy” (<see cref="LatestWins.Overrides"/>) i najwcześniejsze
/// zaliczenie quizu (<see cref="QuizCompletion.Earliest"/>).
/// </summary>
[Collection("app")]
public class ActivityRuleParityTests(MaterialsAppFixture fixture)
{
    private static readonly Guid PlVersion = Guid.Parse("0198c000-0000-7000-8000-0000000000a1");
    private static readonly Guid EnVersion = Guid.Parse("0198c000-0000-7000-8000-0000000000a2");

    /// <summary>Zdarzenie scenariusza: wersja (pl/en), przesunięcie czasu w minutach, procent, pozycja, przyrost czasu.</summary>
    public sealed record Step(string Language, int Minutes, int? Percent = null, int? Position = null, int? Seconds = null)
    {
        public override string ToString() => $"{Language}@{Minutes}:{Percent?.ToString() ?? "-"}/{Position?.ToString() ?? "-"}/{Seconds?.ToString() ?? "-"}";
    }

    public static TheoryData<string, int?, Step[]> Scenarios() => new()
    {
        { "first event", null, [new("pl", 0, 30, 120, 15)] },
        { "first event without values", null, [new("pl", 0)] },
        { "first event with a stored position", 200, [new("pl", 0, 10, 50, 5)] },
        { "first event without position, stored position", 200, [new("pl", 0, 10)] },
        { "percent decrease", null, [new("pl", 0, 60), new("pl", 1, 20), new("pl", 2, 40)] },
        { "time sums", null, [new("pl", 0, Seconds: 10), new("pl", 1, Seconds: 5), new("pl", 2, Seconds: 86_400)] },
        { "late event of another version", null, [new("pl", 5, Position: 100), new("en", 0, Position: 40)] },
        { "late event of the latest version", null, [new("pl", 5, Position: 100), new("pl", 0, Position: 300)] },
        { "language switch", null, [new("pl", 0, Position: 500), new("en", 1, Position: 40), new("pl", 2, Position: 10)] },
        { "event with no position after positions", null, [new("pl", 0, Position: 70), new("en", 1, 50), new("pl", 2, Seconds: 3)] },
        { "late event moves first opened", null, [new("pl", 0, 10), new("pl", -10, 5), new("en", -20, Position: 9)] },
        { "equal times", null, [new("pl", 0, Position: 10), new("en", 0, Position: 20), new("pl", 0, Position: 5)] },
    };

    [Theory]
    [MemberData(nameof(Scenarios))]
    public async Task Recording_progress_stores_exactly_the_state_of_the_merge_rule(string scenario, int? storedPlPosition, Step[] steps)
    {
        _ = scenario;
        var userId = UserId.From("merge-" + Guid.NewGuid().ToString("N")[..12]);
        var contentId = Guid.CreateVersion7();
        if (storedPlPosition is { } storedPl)
        {
            await fixture.WithActivityAsync(async db =>
            {
                db.UserContentPositions.Add(new UserContentPosition
                {
                    Id = Guid.CreateVersion7(), UserId = userId.Value, ContentId = contentId, Language = "pl", Position = storedPl, UpdatedAt = T0,
                });
                await db.SaveChangesAsync(Ct);
            });
        }

        ProgressSnapshot? expected = null;
        var storedPositions = storedPlPosition is { } s ? new Dictionary<string, int> { ["pl"] = s } : [];
        foreach (var step in steps)
        {
            var entry = Entry(contentId, step);
            await using (var scope = fixture.CreateScope())
            {
                var unitOfWork = scope.ServiceProvider.GetRequiredService<IActivityUnitOfWork>();
                await using var transaction = await unitOfWork.BeginTransactionAsync(Ct);
                await scope.ServiceProvider.GetRequiredService<IContentProgressRepository>()
                    .RecordProgressAsync(ContentProgress.Of(userId, contentId), entry, Ct);
                await unitOfWork.SaveChangesAsync(Ct);
                await transaction.CommitAsync(Ct);
            }

            // Pozycja zapisana przed pierwszym zdarzeniem materiału (bez stanu) jest punktem wyjścia reguły w pamięci.
            if (expected is null)
            {
                var stored = storedPositions.TryGetValue(step.Language, out var p) ? p : (int?)null;
                var start = ProgressSnapshot.Start(entry, MaxOf(stored, step.Position));
                expected = start with { Positions = Union(storedPositions, start.Positions) };
            }
            else
            {
                expected = expected.Merge(entry);
            }
        }

        var state = await StateAsync(fixture, userId.Value, contentId);
        var positions = await fixture.WithActivityAsync(db => db.UserContentPositions.AsNoTracking()
            .Where(x => x.UserId == userId.Value && x.ContentId == contentId).ToDictionaryAsync(x => x.Language, x => x.Position, Ct));

        (state.LastVersionId, state.ProgressPercent, state.MaxPosition, state.TimeSpentSec, state.Status, state.CompletedAt)
            .Should().Be((expected!.LastVersionId, expected.ProgressPercent, expected.MaxPosition, expected.TimeSpentSec, expected.Status, expected.CompletedAt));
        (state.FirstOpenedAt, state.LastActivityAt, state.ClientUpdatedAt)
            .Should().Be((expected.FirstOpenedAt, expected.LastActivityAt, expected.ClientUpdatedAt));
        positions.Should().BeEquivalentTo(expected.Positions);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public async Task A_rating_changes_the_stored_one_exactly_when_latest_wins_says_so(int storedOffsetMinutes)
    {
        var userId = UserId.From("rate-" + Guid.NewGuid().ToString("N")[..12]);
        var contentId = Guid.CreateVersion7();
        var storedAt = T0.AddMinutes(storedOffsetMinutes);
        await fixture.WithActivityAsync(async db =>
        {
            db.ContentRatings.Add(new Materials.Activity.Infrastructure.Persistence.ReadModel.ContentRating
            {
                Id = Guid.CreateVersion7(), UserId = userId.Value, ContentId = contentId, Rating = 2, At = storedAt,
            });
            await db.SaveChangesAsync(Ct);
        });
        Rating.TryCreate(5, out var five).Should().BeTrue();

        bool changed;
        await using (var scope = fixture.CreateScope())
        {
            changed = await scope.ServiceProvider.GetRequiredService<IContentRatingRepository>()
                .ApplyLatestAsync(Materials.Activity.Domain.Ratings.ContentRating.Submit(userId, contentId, five, T0), Ct);
        }

        var overrides = LatestWins.Overrides(storedAt, T0);
        changed.Should().Be(overrides);
        var row = await fixture.WithActivityAsync(db => db.ContentRatings.AsNoTracking().SingleAsync(r => r.UserId == userId.Value, Ct));
        (row.Rating, row.At).Should().Be(overrides ? (5, T0) : (2, storedAt));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public async Task A_quiz_completion_keeps_the_time_given_by_the_earliest_rule(int reportedOffsetMinutes)
    {
        var userId = UserId.From("quiz-" + Guid.NewGuid().ToString("N")[..12]);
        var quizId = Guid.CreateVersion7();
        var reported = T0.AddMinutes(reportedOffsetMinutes);
        await fixture.WithActivityAsync(async db =>
        {
            db.UserQuizCompletions.Add(new UserQuizCompletion { Id = Guid.CreateVersion7(), UserId = userId.Value, QuizId = quizId, CompletedAt = T0 });
            await db.SaveChangesAsync(Ct);
        });

        await using (var scope = fixture.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IActivityUnitOfWork>();
            await scope.ServiceProvider.GetRequiredService<IQuizCompletionRepository>().RecordAsync(QuizCompletion.Record(userId, quizId, reported), Ct);
            await unitOfWork.SaveChangesAsync(Ct);
        }

        var row = await fixture.WithActivityAsync(db => db.UserQuizCompletions.AsNoTracking().SingleAsync(q => q.UserId == userId.Value, Ct));
        row.CompletedAt.Should().Be(QuizCompletion.Earliest(T0, reported));
    }

    private static ProgressEntry Entry(Guid contentId, Step step)
    {
        var version = new VersionFacts(contentId, step.Language == "pl" ? PlVersion : EnVersion, step.Language, 90, 60, [], ["mental"]);
        ProgressPercent? percent = step.Percent is { } pv && ProgressPercent.TryCreate(pv, out var p) ? p : null;
        Position? position = step.Position is { } posv && Position.TryCreate(posv, out var pos) ? pos : null;
        TimeSpentDelta? seconds = step.Seconds is { } sv && TimeSpentDelta.TryCreate(sv, out var d) ? d : null;
        return new ProgressEntry(version, T0.AddMinutes(step.Minutes), percent, position, seconds);
    }

    private static int? MaxOf(int? a, int? b) => a is { } x && b is { } y ? Math.Max(x, y) : a ?? b;

    private static Dictionary<string, int> Union(IReadOnlyDictionary<string, int> stored, IReadOnlyDictionary<string, int> started)
    {
        var all = new Dictionary<string, int>(stored);
        foreach (var (language, position) in started)
            all[language] = position;
        return all;
    }
}
