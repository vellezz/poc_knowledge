using MassTransit;
using Materials.Application.Features.Search.RefreshSearchDocument;
using Materials.Contracts;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Worker.Consumers;

/// <summary>
/// Własne zdarzenie <see cref="ContentPublished"/> → <see cref="RefreshSearchDocument"/> materiału w języku. Niedostępny
/// silnik to wyjątek: kolejka indeksowania ponawia go długo (awaria leczy się sama). Ponowienie nie publikuje zdarzenia drugi
/// raz — wiadomość jest już na brokerze. Porażka komendy jest logowana i potwierdzana.
/// </summary>
public sealed partial class ContentPublishedConsumer(ISender sender, ILogger<ContentPublishedConsumer> logger) : IConsumer<ContentPublished>
{
    public async Task Consume(ConsumeContext<ContentPublished> context)
    {
        // Own event: the language code was read from the database when the event was written.
        var result = await sender.Send(new RefreshSearchDocument(context.Message.ContentId, LanguageCode.FromTrusted(context.Message.Language)), context.CancellationToken);
        if (result.Failure is { } failure) LogRejected(logger, context.Message.ContentId, failure.Code);
    }

    [LoggerMessage(301, LogLevel.Warning, "Indexing published content {ContentId} rejected: {ErrorCode}")]
    private static partial void LogRejected(ILogger logger, Guid contentId, string errorCode);
}
