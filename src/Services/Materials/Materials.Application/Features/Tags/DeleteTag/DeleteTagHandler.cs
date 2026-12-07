using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Tags;
using MediatR;

namespace Materials.Application.Features.Tags.DeleteTag;

internal sealed class DeleteTagHandler(ITagRepository tags) : IRequestHandler<DeleteTagCommand, Result>
{
    public async Task<Result> Handle(DeleteTagCommand command, CancellationToken cancellationToken)
    {
        if (!DictionaryCode.Create(command.Code).TryGetValue(out var code, out var invalidCode)) return invalidCode;
        if (!LanguageCode.Create(command.Language, "language").TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        var tag = await tags.FindAsync(code, language, cancellationToken);
        if (tag is null) return TagErrors.NotFound(code, language);
        if (await tags.IsUsedByLiveVersionAsync(tag, cancellationToken)) return TagErrors.InUse(tag.Code, tag.Language);
        tags.Remove(tag);
        return Result.Success();
    }
}
