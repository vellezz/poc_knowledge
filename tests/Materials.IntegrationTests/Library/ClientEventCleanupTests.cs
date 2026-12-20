using Materials.Application.Features.Library.ClientEvents.ForgetOldClientEvents;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Common;
using Materials.IntegrationTests.Infrastructure;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.IntegrationTests.Library;

[Collection("app")]
public class ClientEventCleanupTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private static readonly UserId Reader = UserId.FromStored("czytelnik-1");

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Identifiers_older_than_the_time_to_keep_go_a_batch_at_a_time_and_the_recent_ones_stay()
    {
        var now = DateTimeOffset.UtcNow;
        var recent = Guid.NewGuid();
        await fixture.WithTestDbAsync(async db =>
        {
            db.ProcessedClientEvents.AddRange(
                ProcessedClientEvent.For(Reader, Guid.NewGuid(), now.AddDays(-200)),
                ProcessedClientEvent.For(Reader, Guid.NewGuid(), now.AddDays(-120)),
                ProcessedClientEvent.For(Reader, Guid.NewGuid(), now.AddDays(-91)),
                ProcessedClientEvent.For(Reader, recent, now.AddDays(-89)));
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        (await ForgetAsync(atMost: 2)).Should().Be(2);
        (await ForgetAsync(atMost: 2)).Should().Be(1);
        (await ForgetAsync(atMost: 2)).Should().Be(0);

        var left = await fixture.WithTestDbAsync(db => db.ProcessedClientEvents.Select(p => p.ClientEventId).ToListAsync(TestContext.Current.CancellationToken));
        left.Should().Equal(recent);
    }

    private async Task<int> ForgetAsync(int atMost)
    {
        await using var scope = fixture.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>()
            .Send(new ForgetOldClientEventsCommand(TimeSpan.FromDays(90), atMost), TestContext.Current.CancellationToken);
        result.TryGetValue(out var removed, out _).Should().BeTrue();
        return removed;
    }
}
