using Materials.Domain.Library.CatalogView;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Progress;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.IntegrationTests.Library.ActivityApi;

namespace Materials.IntegrationTests.Library;

/// <summary>
/// Reguła łączenia postępu istnieje raz, w agregacie <see cref="ContentProgress"/>. Te same zdarzenia wysłane przez API
/// (każde w osobnej partii, w kolejności scenariusza) zostawiają w bazie dokładnie stan, który agregat liczy w pamięci —
/// razem z pozycjami w językach.
/// </summary>
[Collection("app")]
public class ActivityRuleParityTests(MaterialsAppFixture fixture)
{
    /// <summary>Zdarzenie scenariusza: wersja (pl/en), przesunięcie czasu w minutach, procent, pozycja, przyrost czasu.</summary>
    public sealed record Step(string Language, int Minutes, int? Percent = null, int? Position = null, int? Seconds = null)
    {
        public override string ToString() => $"{Language}@{Minutes}:{Percent?.ToString() ?? "-"}/{Position?.ToString() ?? "-"}/{Seconds?.ToString() ?? "-"}";
    }

    public static TheoryData<string, Step[]> Scenarios() => new()
    {
        { "first event", [new("pl", 0, 30, 120, 15)] },
        { "first event without values", [new("pl", 0)] },
        { "percent decrease", [new("pl", 0, 60), new("pl", 1, 20), new("pl", 2, 40)] },
        { "time sums", [new("pl", 0, Seconds: 10), new("pl", 1, Seconds: 5), new("pl", 2, Seconds: 86_400)] },
        { "late event of another version", [new("pl", 5, Position: 100), new("en", 0, Position: 40)] },
        { "late event of the latest version", [new("pl", 5, Position: 100), new("pl", 0, Position: 300)] },
        { "language switch", [new("pl", 0, Position: 500), new("en", 1, Position: 40), new("pl", 2, Position: 10)] },
        { "event with no position after positions", [new("pl", 0, Position: 70), new("en", 1, 50), new("pl", 2, Seconds: 3)] },
        { "late event moves first opened", [new("pl", 0, 10), new("pl", -10, 5), new("en", -20, Position: 9)] },
        { "equal times", [new("pl", 0, Position: 10), new("en", 0, Position: 20), new("pl", 0, Position: 5)] },
    };

    [Theory]
    [MemberData(nameof(Scenarios))]
    public async Task Recording_progress_through_the_api_stores_exactly_the_state_of_the_aggregate(string scenario, Step[] steps)
    {
        _ = scenario;
        var userId = "merge-" + Guid.NewGuid().ToString("N")[..12];
        var pl = await SeedContentAsync(fixture, "parity-" + Guid.NewGuid().ToString("N")[..8]);
        var en = await AddVersionAsync(fixture, pl.ContentId, "en");
        var versions = new Dictionary<string, VersionFacts>
        {
            ["pl"] = new(pl.ContentId, pl.VersionId, "pl", 90, 60, [], ["mental"]),
            ["en"] = new(pl.ContentId, en.VersionId, "en", 90, 60, [], ["mental"]),
        };
        using var client = fixture.User(userId);

        ContentProgress? expected = null;
        foreach (var step in steps)
        {
            var seeded = step.Language == "pl" ? pl : en;
            var report = new ProgressReport(T0.AddMinutes(step.Minutes), step.Percent, step.Position, step.Seconds);
            (await client.PostAsync(Progress(seeded, report.At, step.Percent, step.Position, step.Seconds))).Single().Status.Should().Be("applied");
            if (expected is null) expected = ContentProgress.StartWithReport(UserId.From(userId), versions[step.Language], report);
            else expected.Report(versions[step.Language], report);
        }

        var state = await StateAsync(fixture, userId, pl.ContentId);
        var positions = await fixture.WithTestDbAsync(db => db.UserContentPositions.AsNoTracking()
            .Where(x => x.UserId == userId && x.ContentId == pl.ContentId).ToDictionaryAsync(x => x.Language, x => x.Position, Ct));

        (state.LastVersionId, state.ProgressPercent, state.MaxPosition, state.TimeSpentSec, state.Status, state.CompletedAt)
            .Should().Be((expected!.LastVersionId, expected.ProgressPercent, expected.MaxPosition, expected.TimeSpentSec, expected.Status, expected.CompletedAt));
        (state.FirstOpenedAt, state.LastActivityAt, state.ClientUpdatedAt)
            .Should().Be((expected.FirstOpenedAt, expected.LastActivityAt, expected.ClientUpdatedAt));
        positions.Should().BeEquivalentTo(expected.Positions.ToDictionary(p => p.Language, p => p.Position));
    }
}
