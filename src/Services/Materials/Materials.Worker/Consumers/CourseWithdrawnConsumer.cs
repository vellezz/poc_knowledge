using MassTransit;
using Materials.Application.Features.Search.RefreshSearchDocument;
using Materials.Contracts;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Worker.Consumers;

public sealed class CourseWithdrawnConsumer(ISender sender, ILogger<CourseWithdrawnConsumer> logger) : IConsumer<CourseWithdrawn>
{
    public async Task Consume(ConsumeContext<CourseWithdrawn> context)
    {
        var result = LanguageCode.Create(context.Message.Language).TryGetValue(out var language, out var invalid)
            ? await sender.Send(new RefreshSearchDocumentCommand(context.Message.CourseId, language), context.CancellationToken)
            : invalid;
        if (result.Failure is { } failure)
            logger.LogWarning("Indexing withdrawn course {CourseId} rejected: {ErrorCode}", context.Message.CourseId, failure.Code);
    }
}
