using Materials.Domain.Markup;

namespace Materials.Domain.Workflow;

// Only the markdown is kept. The blocks for the application and the plain text for the search are computed from it when they are needed.
public sealed record Body
{
    private Body(string markdown, int formatVersion)
    {
        Markdown = markdown;
        FormatVersion = formatVersion;
    }

    public static Body Empty { get; } = new(string.Empty, MarkupFormat.FormatVersion);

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
