using MassTransit;
using Materials.Application.Features.Search.RefreshSearchDocument;
using Materials.Contracts;
using MediatR;

namespace Materials.Worker.Consumers;

/// <summary>
/// Własne zdarzenie <see cref="ContentWithdrawn"/> → <see cref="RefreshSearchDocument"/> materiału w języku (dokument znika,
/// gdy materiał nie jest już opublikowany w tym języku). Błędy jak w <see cref="ContentPublishedConsumer"/>.
/// </summary>
public sealed class ContentWithdrawnConsumer(ISender sender) : IConsumer<ContentWithdrawn>
{
    public Task Consume(ConsumeContext<ContentWithdrawn> context)
        => sender.Send(new RefreshSearchDocument(context.Message.ContentId, context.Message.Language), context.CancellationToken);
}
