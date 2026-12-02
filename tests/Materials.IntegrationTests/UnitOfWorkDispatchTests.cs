using Materials.Application.BuildingBlocks;
using Materials.Domain.Library.CatalogView;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Progress.Events;
using Materials.Infrastructure.Persistence.Write;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.IntegrationTests;

/// <summary>
/// Zdarzenia domenowe podniesione przez handlery zdarzeń (reakcje) nie giną po cichu: jednostka pracy przekazuje je dalej
/// w tej samej transakcji, aż żadne nie zostanie, a łańcuch, który się nie kończy, przerywa zapis wyjątkiem.
/// </summary>
[Collection("app")]
public class UnitOfWorkDispatchTests(MaterialsAppFixture fixture)
{
    private static readonly VersionFacts Version = new(Guid.CreateVersion7(), Guid.CreateVersion7(), "pl", null, null, [], ["mental"]);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_event_raised_by_a_reaction_reaches_its_handlers_in_the_same_save()
    {
        var progress = NewProgress();
        var reopen = new Reopen(progress, times: 1);
        await using var host = fixture.WithServices(s => s.AddSingleton<IDomainEventHandler<ContentOpened>>(reopen));

        await SaveAsync(host, progress);

        reopen.Seen.Should().Be(2, "zdarzenie podniesione przez reakcję doszło do handlera w następnej rundzie");
        progress.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public async Task Reactions_that_keep_raising_events_stop_the_save_after_the_round_limit()
    {
        var progress = NewProgress();
        var reopen = new Reopen(progress, times: int.MaxValue);
        await using var host = fixture.WithServices(s => s.AddSingleton<IDomainEventHandler<ContentOpened>>(reopen));

        var save = () => SaveAsync(host, progress);

        (await save.Should().ThrowAsync<InvalidOperationException>()).WithMessage($"*{MaterialsWriteDbContext.MaxDispatchRounds}*");
        reopen.Seen.Should().Be(MaterialsWriteDbContext.MaxDispatchRounds - 1);
    }

    private static ContentProgress NewProgress()
        => ContentProgress.StartWithOpening(UserId.From("dispatch-" + Guid.NewGuid().ToString("N")[..8]), Version, DateTimeOffset.UtcNow);

    /// <summary>Zapis nowego postępu w transakcji, której test nie zatwierdza (nie zostawia danych).</summary>
    private static async Task SaveAsync(WebApplicationFactory<Program> host, ContentProgress progress)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await using var transaction = await unitOfWork.BeginTransactionAsync(Ct);
        scope.ServiceProvider.GetRequiredService<IContentProgressRepository>().Add(progress);
        await unitOfWork.SaveChangesAsync(Ct);
    }

    /// <summary>Reakcja na otwarcie, która <paramref name="times"/> razy otwiera ten sam materiał ponownie (nowe <see cref="ContentOpened"/>).</summary>
    private sealed class Reopen(ContentProgress progress, int times) : IDomainEventHandler<ContentOpened>
    {
        public int Seen { get; private set; }

        public Task HandleAsync(ContentOpened opened, CancellationToken ct)
        {
            if (++Seen <= times) progress.Open(Version, opened.OccurredAt.AddSeconds(1));
            return Task.CompletedTask;
        }
    }
}
