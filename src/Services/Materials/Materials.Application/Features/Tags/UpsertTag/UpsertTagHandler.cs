using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Languages;
using Materials.Domain.Tags;
using MediatR;

namespace Materials.Application.Features.Tags.UpsertTag;

internal sealed class UpsertTagHandler(ITagRepository tags, IReferenceDirectory directory) : IRequestHandler<UpsertTagCommand, Result<Upserted<DictionariesTagDto>>>
{
    public async Task<Result<Upserted<DictionariesTagDto>>> Handle(UpsertTagCommand command, CancellationToken cancellationToken)
    {
        if (command.Language is not { } language || !await directory.LanguageExistsAsync(language, cancellationToken)) return LanguageErrors.Unknown(command.Language);
        var code = command.Code!.Value;
        var name = command.Input.Name!;
        var tag = await tags.FindAsync(code, language, cancellationToken);
        if (tag is not null)
        {
            tag.Rename(name);
            return new Upserted<DictionariesTagDto>(ToDto(tag), Created: false);
        }

        tag = Tag.Create(code, language, name);
        tags.Add(tag);
        return new Upserted<DictionariesTagDto>(ToDto(tag), Created: true);
    }

    private static DictionariesTagDto ToDto(Tag tag) => new(tag.Code.Value, tag.Language.Value, tag.Name);
}
