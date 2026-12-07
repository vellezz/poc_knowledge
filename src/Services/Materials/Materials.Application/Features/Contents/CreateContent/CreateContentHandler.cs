using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using MediatR;

namespace Materials.Application.Features.Contents.CreateContent;

internal sealed class CreateContentHandler(IContentRepository contents, TimeProvider clock) : IRequestHandler<CreateContentCommand, Result<Guid>>
{
    public Task<Result<Guid>> Handle(CreateContentCommand command, CancellationToken cancellationToken)
    {
        if (!EnumText.TryParse<ContentType>(command.Type, out var type)) return Task.FromResult<Result<Guid>>(ContentErrors.UnknownType);
        var content = Content.Create(type, clock.GetUtcNow());
        contents.Add(content);
        return Task.FromResult<Result<Guid>>(content.Id.Value);
    }
}
