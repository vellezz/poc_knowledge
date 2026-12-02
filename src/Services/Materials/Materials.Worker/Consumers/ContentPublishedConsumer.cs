using MassTransit;
using Materials.Application.Features.Search.RefreshSearchDocument;
using Materials.Contracts;
using MediatR;

namespace Materials.Worker.Consumers;

/// <summary>
/// Własne zdarzenie <see cref="ContentPublished"/> → <see cref="RefreshSearchDocument"/> materiału w języku. Niedostępny
/// silnik to wyjątek: ponowienia, potem <c>materials-search-index_error</c> (naprawa: przeniesienie wiadomości albo przebudowa
/// indeksu). Ponowienie nie publikuje zdarzenia drugi raz — wiadomość jest już na brokerze.
/// </summary>
public sealed class ContentPublishedConsumer(ISender sender) : IConsumer<ContentPublished>
{
    public Task Consume(ConsumeContext<ContentPublished> context)
        => sender.Send(new RefreshSearchDocument(context.Message.ContentId, context.Message.Language), context.CancellationToken);
}
