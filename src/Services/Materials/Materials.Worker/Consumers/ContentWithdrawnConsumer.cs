using MassTransit;
using Materials.Application.Features.Search.RefreshSearchDocument;
using Materials.Contracts;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Worker.Consumers;

public sealed class ContentWithdrawnConsumer(ISender sender, ILogger<ContentWithdrawnConsumer> logger) : IConsumer<ContentWithdrawn>
{
    public async Task Consume(ConsumeContext<ContentWithdrawn> context)
    {
        var result = LanguageCode.Create(context.Message.Language).TryGetValue(out var language, out var invalid)
            ? await sender.Send(new RefreshSearchDocumentCommand(context.Message.ContentId, language), context.CancellationToken)
            : invalid;
        if (result.Failure is { } failure)
            logger.LogWarning("Indexing withdrawn content {ContentId} rejected: {ErrorCode}", context.Message.ContentId, failure.Code);
    }
}
