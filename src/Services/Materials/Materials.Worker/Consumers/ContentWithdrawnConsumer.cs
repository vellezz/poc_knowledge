using MassTransit;
using Materials.Application.Features.Search.RefreshSearchDocument;
using Materials.Contracts;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Worker.Consumers;

/// <summary>
/// Własne zdarzenie <see cref="ContentWithdrawn"/> → <see cref="RefreshSearchDocument"/> materiału w języku (dokument znika,
/// gdy materiał nie jest już opublikowany w tym języku). Błędy jak w <see cref="ContentPublishedConsumer"/>.
/// </summary>
public sealed partial class ContentWithdrawnConsumer(ISender sender, ILogger<ContentWithdrawnConsumer> logger) : IConsumer<ContentWithdrawn>
{
    public async Task Consume(ConsumeContext<ContentWithdrawn> context)
    {
        // Own event: the language code was read from the database when the event was written.
        var result = await sender.Send(new RefreshSearchDocument(context.Message.ContentId, LanguageCode.FromTrusted(context.Message.Language)), context.CancellationToken);
        if (result.Failure is { } failure) LogRejected(logger, context.Message.ContentId, failure.Code);
    }

    [LoggerMessage(302, LogLevel.Warning, "Indexing withdrawn content {ContentId} rejected: {ErrorCode}")]
    private static partial void LogRejected(ILogger logger, Guid contentId, string errorCode);
}
