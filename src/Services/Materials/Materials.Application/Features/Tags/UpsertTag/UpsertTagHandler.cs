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
        if (await directory.FindLanguageAsync(command.Language, cancellationToken) is not { } language) return LanguageErrors.Unknown(command.Language);
        var name = command.Input.Name!;
        var tag = await tags.FindAsync(command.Code, language.Value, cancellationToken);
        if (tag is not null)
        {
            tag.Rename(name);
            return new Upserted<TagDto>(ToDto(tag), Created: false);
        }

        tag = Tag.Create(DictionaryCode.FromTrusted(command.Code), language, name);
        tags.Add(tag);
        return new Upserted<TagDto>(ToDto(tag), Created: true);
    }

    private static TagDto ToDto(Tag tag) => new(tag.Code.Value, tag.Language.Value, tag.Name);
}
