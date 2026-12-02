using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Tags;

namespace Materials.Application.Features.Tags.DeleteTag;

internal sealed class DeleteTagHandler(ITagRepository tags) : ICommandHandler<DeleteTag>
{
    public async Task<Result> Handle(DeleteTag command, CancellationToken cancellationToken)
    {
        var tag = command is { Code: { } code, Language: { } language } ? await tags.FindAsync(code, language, cancellationToken) : null;
        if (tag is null) return TagErrors.NotFound(command.Code, command.Language);
        if (await tags.IsUsedByLiveContentAsync(tag, cancellationToken)) return TagErrors.InUse(tag.Code, tag.Language);
        tags.Remove(tag);
        return Result.Success();
    }
}
