using Materials.Application.BuildingBlocks;
using Materials.Domain.Library.CatalogView;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Progress.Events;
using Materials.Domain.Library.Quizzes;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.IntegrationTests;

/// <summary>
/// Jednostka pracy jak we wzorcu: zdarzenia domenowe → handlery → jeden zapis. Handler, który podniósłby nowe zdarzenie domenowe
/// (zmieniłby agregat), kończy zapis wyjątkiem — zdarzenie zagnieżdżone nie ginie po cichu.
/// </summary>
[Collection("app")]
public class UnitOfWorkDispatchTests(MaterialsAppFixture fixture)
{
    private static readonly VersionFacts Version = new(Guid.CreateVersion7(), Guid.CreateVersion7(), Lang("pl"), null, null, [], [Exp("mental")]);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Events_are_handed_to_their_handlers_once_before_the_single_save()
    {
        var progress = NewProgress();
        var seen = new Reopen(progress, reopen: false);
        await using var host = fixture.WithServices(s => s.AddSingleton<IDomainEventHandler<ContentOpened>>(seen));

        await SaveAsync(host, progress);

        seen.Seen.Should().Be(1);
        progress.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public async Task A_handler_that_raises_a_new_domain_event_stops_the_save()
    {
        var progress = NewProgress();
        var reopen = new Reopen(progress, reopen: true);
        await using var host = fixture.WithServices(s => s.AddSingleton<IDomainEventHandler<ContentOpened>>(reopen));

        var save = () => SaveAsync(host, progress);

        (await save.Should().ThrowAsync<InvalidOperationException>()).WithMessage("*ContentOpened*");
        reopen.Seen.Should().Be(1, "zdarzenie zagnieżdżone nie trafia do handlerów");
    }

    private static ContentProgress NewProgress()
    {
        var progress = ContentProgress.NotStarted(UserId.From("dispatch-" + Guid.NewGuid().ToString("N")[..8]), Version.ContentId);
        progress.Open(Version, ProgressReport.Opening(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow), PassedQuizzes.Of([]));
        return progress;
    }

    /// <summary>Zapis nowego postępu w transakcji, której test nie zatwierdza (nie zostawia danych).</summary>
    private static async Task SaveAsync(WebApplicationFactory<Program> host, ContentProgress progress)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await using var transaction = await unitOfWork.BeginTransactionAsync(Ct);
        scope.ServiceProvider.GetRequiredService<IContentProgressRepository>().Add(progress);
        await unitOfWork.SaveChangesAsync(Ct);
    }

    /// <summary>Handler otwarcia, który (gdy <paramref name="reopen"/>) zmienia agregat — otwiera materiał ponownie.</summary>
    private sealed class Reopen(ContentProgress progress, bool reopen) : IDomainEventHandler<ContentOpened>
    {
        public int Seen { get; private set; }

        public Task HandleAsync(ContentOpened opened, CancellationToken ct)
        {
            Seen++;
            if (reopen) progress.Open(Version, ProgressReport.Opening(opened.OccurredAt.AddSeconds(1), opened.OccurredAt), PassedQuizzes.Of([]));
            return Task.CompletedTask;
        }
    }
}
