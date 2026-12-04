using Materials.Domain.Contents;
using Materials.Domain.Markup;

namespace Materials.Domain.ContentVersions;

// Only the markdown is kept. The blocks for the application and the plain text for the search are computed from it when they are needed.
public sealed record Body
{
    private Body(string markdown, int formatVersion)
    {
        Markdown = markdown;
        FormatVersion = formatVersion;
    }

    public string Markdown { get; }

    public int FormatVersion { get; }

    public static Body From(MarkupResult markup)
    {
        if (!markup.IsValid)
        {
            throw new ArgumentException("Zapisać można tylko poprawną treść.", nameof(markup));
        }

        return new Body(markup.Markdown, MarkupFormat.FormatVersion);
    }
}
