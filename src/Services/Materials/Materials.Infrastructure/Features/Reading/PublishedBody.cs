using Materials.Domain.Markup;

namespace Materials.Infrastructure.Features.Reading;

// The blocks are not stored: every read computes them from the markdown of the published version.
internal sealed class PublishedBody(IMarkupProcessor markup)
{
    public MarkupResult Process(string markdown)
    {
        var body = markup.Process(markdown);
        if (!body.IsValid) throw new InvalidOperationException("Treść opublikowanej wersji nie przechodzi walidacji formatu.");
        return body;
    }
}
