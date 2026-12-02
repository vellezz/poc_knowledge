using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Tags;

namespace Materials.Application.Features.Dictionaries;

internal sealed class DeleteTagHandler(ITagRepository tags) : ICommandHandler<DeleteTag>
{
    public async Task<Result> Handle(DeleteTag command, CancellationToken cancellationToken)
    {
        var tag = await tags.FindAsync(command.Code, command.Language, cancellationToken);
        if (tag is null) return TagErrors.NotFound(command.Code, command.Language);
        var deletion = tag.Delete(await tags.IsUsedByLiveContentAsync(tag, cancellationToken));
        if (deletion.IsSuccess) tags.Remove(tag);
        return deletion;
    }
}
