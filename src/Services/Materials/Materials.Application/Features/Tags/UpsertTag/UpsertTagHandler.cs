using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Languages;
using Materials.Domain.Tags;

namespace Materials.Application.Features.Tags.UpsertTag;

/// <summary>
/// Tag w języku ze słownika: nowy albo przemianowany. Równoległe utworzenie tego samego tagu rozstrzyga indeks unikalny,
/// a ponowione wykonanie przegranego zmienia nazwę już istniejącego.
/// </summary>
internal sealed class UpsertTagHandler(ITagRepository tags, IReferenceDirectory directory) : ICommandHandler<UpsertTag, Result<Upserted<TagDto>>>
{
    public async Task<Result<Upserted<TagDto>>> Handle(UpsertTag command, CancellationToken cancellationToken)
    {
        if (command.Language is not { } language || !await directory.LanguageExistsAsync(language, cancellationToken)) return LanguageErrors.Unknown(command.Language);
        var code = command.Code!.Value;
        var name = command.Input.Name!;
        var tag = await tags.FindAsync(code, language, cancellationToken);
        if (tag is not null)
        {
            tag.Rename(name);
            return new Upserted<TagDto>(ToDto(tag), Created: false);
        }

        tag = Tag.Create(code, language, name);
        tags.Add(tag);
        return new Upserted<TagDto>(ToDto(tag), Created: true);
    }

    private static TagDto ToDto(Tag tag) => new(tag.Code.Value, tag.Language.Value, tag.Name);
}
