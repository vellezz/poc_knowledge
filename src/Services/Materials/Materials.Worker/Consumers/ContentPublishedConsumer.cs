using MassTransit;
using Materials.Application.Features.Search.RefreshSearchDocument;
using Materials.Contracts;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Worker.Consumers;

public sealed class ContentPublishedConsumer(ISender sender, ILogger<ContentPublishedConsumer> logger) : IConsumer<ContentPublished>
{
    public async Task Consume(ConsumeContext<ContentPublished> context)
    {
        var result = await sender.Send(new RefreshSearchDocumentCommand(context.Message.ContentId, LanguageCode.FromTrusted(context.Message.Language)), context.CancellationToken);
        if (result.Failure is { } failure)
            logger.LogWarning("Indexing published content {ContentId} rejected: {ErrorCode}", context.Message.ContentId, failure.Code);
    }
}
