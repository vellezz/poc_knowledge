using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Languages;
using Materials.Domain.Tags;
using MediatR;

namespace Materials.Application.Features.Tags.UpsertTag;

internal sealed class UpsertTagHandler(ITagRepository tags, IReferenceDirectory directory) : IRequestHandler<UpsertTagCommand, Result<Upserted<DictionariesTagDto>>>
{
    public async Task<Result<Upserted<DictionariesTagDto>>> Handle(UpsertTagCommand command, CancellationToken cancellationToken)
    {
        if (command.Code is not { } code) return CodeFormat.Invalid(DictionaryCode.MaxLength);
        if (command.Language is not { } language || !await directory.LanguageExistsAsync(language, cancellationToken)) return LanguageErrors.Unknown(command.Language);
        var tag = await tags.FindAsync(code, language, cancellationToken);
        if (tag is not null)
        {
            if (tag.Rename(command.Input.Name).TryGetFailure(out var invalid)) return invalid;
            return new Upserted<DictionariesTagDto>(ToDto(tag), Created: false);
        }

        if (!Tag.Create(code, language, command.Input.Name).TryGetValue(out tag, out var failure)) return failure;
        tags.Add(tag);
        return new Upserted<DictionariesTagDto>(ToDto(tag), Created: true);
    }

    private static DictionariesTagDto ToDto(Tag tag) => new(tag.Code.Value, tag.Language.Value, tag.Name);
}
