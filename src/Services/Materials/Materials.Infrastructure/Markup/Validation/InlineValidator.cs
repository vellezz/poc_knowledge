using Markdig.Extensions.TaskLists;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Materials.Domain.Markup;
using Materials.Infrastructure.Markup.Parsing;
using static Materials.Infrastructure.Markup.MarkupErrorCodes;

namespace Materials.Infrastructure.Markup.Validation;

internal sealed class InlineValidator(SyntaxErrors errors)
{
    private const string MediaPrefix = "media:";
    private const string ContentPrefix = "content:";
    private static readonly string[] LinkCodePrefixes = ["cite:", "term:"];

    private readonly List<(string Id, Inline Link)> _placeLinks = [];

    public IReadOnlyList<(string Id, Inline Link)> PlaceLinks => _placeLinks;

    public void Validate(ContainerInline? container, InlineRules rules)
    {
        if (container is null)
        {
            return;
        }

        foreach (var inline in errors.Allowed(container))
        {
            switch (inline)
            {
                case LiteralInline or LineBreakInline:
                    break;
                case TaskList when rules.TaskListAllowed:
                    break;
                case TaskList:
                    errors.Report(InlineNotAllowed, inline, "Pole do odhaczania „[ ]” jest dozwolone tylko w bloku :::checklist.");
                    break;
                case LinkDelimiterInline unmatchedBracket:
                    Validate(unmatchedBracket, rules);
                    break;
                case EmphasisInline or LinkInline or MalformedLinkInline when rules.PlainTextRule is { } plainTextRule:
                    errors.Report(InlineNotAllowed, inline, plainTextRule);
                    break;
                case EmphasisInline { DelimiterChar: '*' } emphasis:
                    Validate(emphasis, rules);
                    break;
                case EmphasisInline:
                    errors.Report(InlineNotAllowed, inline, "Dozwolone formatowanie to tylko **pogrubienie** i *kursywa*.");
                    break;
                case LinkInline or MalformedLinkInline when rules.InsideLink:
                    errors.Report(InlineNotAllowed, inline, "Tekst linku nie może zawierać linku ani obrazu.");
                    break;
                case LinkInline { IsImage: true } image when rules.ImagesAllowed:
                    ValidateImage(image);
                    break;
                case LinkInline { IsImage: true }:
                    errors.Report(InlineNotAllowed, inline, "Obraz stoi w osobnym akapicie, nie w środku tekstu.");
                    break;
                case LinkInline link:
                    ValidateLinkTarget(link.Url, link);
                    Validate(link, rules with { InsideLink = true });
                    break;
                case MalformedLinkInline malformed:
                    if (ValidateLinkTarget(malformed.Target, malformed))
                    {
                        errors.Report(InlineNotAllowed, malformed, $"Niepoprawny zapis linku do „{malformed.Target}”; link zapisuje się jako [tekst](cel).");
                    }

                    break;
                default:
                    var (code, message) = AllowedNodes.Reject(inline);
                    errors.Report(code, inline, message);
                    break;
            }
        }
    }

    private bool ValidateLinkTarget(string? target, Inline link)
    {
        target ??= "";
        if (target.StartsWith("https:", StringComparison.OrdinalIgnoreCase))
        {
            if (ValueFormats.IsHttpsUrl(target))
            {
                return true;
            }

            errors.Report(LinkSchemeNotAllowed, link, $"Niepoprawny adres linku „{target}”.");
            return false;
        }

        if (target.StartsWith(ContentPrefix, StringComparison.Ordinal))
        {
            var id = target[ContentPrefix.Length..];
            if (ValueFormats.IsContentId(id))
            {
                return true;
            }

            errors.Report(InvalidCode, link, $"Niepoprawny identyfikator „{id}” w linku {ContentPrefix}: {ValueFormats.ContentIdRule}.");
            return false;
        }

        if (target.StartsWith('#'))
        {
            var place = target[1..];
            if (ValueFormats.IsCode(place))
            {
                _placeLinks.Add((place, link));
                return true;
            }

            errors.Report(InvalidCode, link, $"Niepoprawne miejsce „{place}” w linku: {ValueFormats.CodeRule}.");
            return false;
        }

        foreach (var prefix in LinkCodePrefixes)
        {
            if (target.StartsWith(prefix, StringComparison.Ordinal))
            {
                var code = target[prefix.Length..];
                if (ValueFormats.IsCode(code))
                {
                    return true;
                }

                errors.Report(InvalidCode, link, $"Niepoprawny kod „{code}” w linku {prefix}: {ValueFormats.CodeRule}.");
                return false;
            }
        }

        errors.Report(LinkSchemeNotAllowed, link,
            $"Niedozwolony cel linku „{target}”. Link prowadzi do https:, content:id, cite:kod, term:kod albo #id miejsca w tym tekście.");
        return false;
    }

    public void ValidateImage(LinkInline image)
    {
        var url = image.Url ?? "";
        if (!url.StartsWith(MediaPrefix, StringComparison.Ordinal))
        {
            errors.Report(ImageUrlNotAllowed, image, $"Obraz wskazuje się identyfikatorem z rejestru mediów: ![opis](media:id), nie adresem „{url}”.");
        }
        else if (url[MediaPrefix.Length..] is var id && !ExternalId.TryParse(id, out _))
        {
            errors.Report(InvalidCode, image, $"Niepoprawny identyfikator „{id}” w obrazie media:: {ValueFormats.ExternalIdRule}.");
        }

        if (!image.Descendants<LiteralInline>().Any(literal => !literal.Content.IsEmptyOrWhitespace()))
        {
            errors.Report(ImageAltMissing, image, "Obraz musi mieć tekst alternatywny: ![opis](media:id).");
        }

        Validate(image, InlineRules.Plain("Tekst alternatywny obrazu to zwykły tekst bez formatowania i linków."));
    }

    public static bool IsSingleImage(ParagraphBlock paragraph, out LinkInline image)
    {
        image = null!;
        var meaningful = paragraph.Inline?.Where(inline => !IsBlank(inline)).Take(2).ToList();
        if (meaningful is [LinkInline { IsImage: true } single])
        {
            image = single;
            return true;
        }

        return false;
    }

    public static bool IsImagesOnly(ContainerInline inlines) =>
        inlines.Any(inline => inline is LinkInline { IsImage: true })
        && inlines.All(inline => inline is LinkInline { IsImage: true } or LineBreakInline || IsBlank(inline));

    private static bool IsBlank(Inline inline) => inline is LiteralInline literal && literal.Content.IsEmptyOrWhitespace();
}
